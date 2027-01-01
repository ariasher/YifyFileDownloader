using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Services;

namespace YifyCommon.Logging;

public enum FileLogStream { Api, Desktop, ApiCollection, DesktopCollection }

public static class FileLoggerFactory
{
    // A fixed stream name keeps rolling and retention independent between hosts.
    // Collection callers own/dispose a logger built from their immutable run snapshot.
    public static Logger Create(FileLoggingSettings settings, FileLogStream stream, string? explicitBootstrapPath = null)
    {
        new ApplicationSettings { Logging = settings }.EnsureValid();
        var name = stream switch
        {
            FileLogStream.Api => "api",
            FileLogStream.Desktop => "desktop",
            FileLogStream.ApiCollection => "api-collection",
            FileLogStream.DesktopCollection => "desktop-collection",
            _ => throw new ArgumentOutOfRangeException(nameof(stream))
        };
        var path = string.IsNullOrWhiteSpace(explicitBootstrapPath)
            ? (string.IsNullOrEmpty(settings.Directory) ? DatabaseBootstrap.DefaultLogPath(name) : Path.Combine(settings.Directory, name + ".log"))
            : explicitBootstrapPath;
        if (!Path.IsPathFullyQualified(path) || string.IsNullOrWhiteSpace(Path.GetFileName(path)))
            throw new InvalidOperationException("Log file path must be an absolute file path.");
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        // Fail early if the configured directory cannot accept writes, without touching existing logs.
        using (new FileStream(Path.Combine(directory, Path.GetRandomFileName()), FileMode.CreateNew,
                   FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }

        return new LoggerConfiguration()
            .MinimumLevel.Is(Enum.Parse<LogEventLevel>(settings.MinimumLevel.ToString()))
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("LogStream", name)
            .WriteTo.File(path,
                rollingInterval: Enum.Parse<RollingInterval>(settings.RollingInterval.ToString()),
                retainedFileCountLimit: settings.RetainedFileCount,
                fileSizeLimitBytes: settings.FileSizeLimitBytes,
                rollOnFileSizeLimit: true,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
            .CreateLogger();
    }

    // Bootstrap log is required before a database/migration exists (including EF design time).
    // Only a deliberately saved settings row overrides bootstrap logging; no DB writes here.
    public static Logger SelectHostLogger(string connectionString, Logger bootstrap, FileLogStream stream)
    {
        try
        {
            var sqlite = new SqliteConnectionStringBuilder(connectionString) { Mode = SqliteOpenMode.ReadOnly };
            if (!File.Exists(sqlite.DataSource)) return bootstrap;
            using var connection = new SqliteConnection(sqlite.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name='APPLICATION_SETTINGS')";
            if (Convert.ToInt64(command.ExecuteScalar()) == 0) return bootstrap;

            var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
            using var db = new YTSDbContext(options);
            var row = db.ApplicationSettings.AsNoTracking().SingleOrDefault(r => r.Id == 1);
            if (row is null) return bootstrap;
            var stored = ApplicationSettingsService.ToSnapshot(row);
            var configured = Create(stored.Settings.Logging, stream);
            bootstrap.Dispose();
            return configured;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException
            or InvalidOperationException or ValidationException or ArgumentException)
        {
            // Preserve diagnostics and the configuration repair UI without exposing DB/path contents.
            // This fallback does not alter stored configuration; execution still validates its own snapshot.
            bootstrap.Warning("Persisted host logging could not be initialized ({ErrorType}); bootstrap logging remains active.",
                ex.GetType().Name);
            return bootstrap;
        }
    }
}
