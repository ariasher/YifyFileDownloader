using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Serilog;
using YifyCommon.Logging;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Services;

namespace YifyTests.Integration;

public sealed class FileLoggerFactoryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "YifyFileLoggingTests", Guid.NewGuid().ToString("N"));

    public FileLoggerFactoryTests() => Directory.CreateDirectory(root);

    [Fact]
    public void ConfiguredLevelAndStreamPaths_WriteOnlyToExpectedFiles()
    {
        var settings = new FileLoggingSettings { Directory = root, MinimumLevel = FileLogLevel.Debug };
        using (var logger = FileLoggerFactory.Create(settings, FileLogStream.Api))
        {
            logger.Verbose("hidden-verbose-marker");
            logger.Debug("visible-debug-marker");
            logger.ForContext("RunId", 123).Information("visible-info-marker");
        }
        using (var desktop = FileLoggerFactory.Create(settings, FileLogStream.Desktop))
            desktop.Information("desktop-marker");

        var api = File.ReadAllText(Assert.Single(Directory.GetFiles(root, "api*.log")));
        Assert.Contains("visible-debug-marker", api);
        Assert.Contains("visible-info-marker", api);
        Assert.Contains("RunId", api);
        Assert.DoesNotContain("hidden-verbose-marker", api);
        Assert.DoesNotContain("desktop-marker", api);
        Assert.Contains("desktop-marker", File.ReadAllText(Assert.Single(Directory.GetFiles(root, "desktop*.log"))));
    }

    [Fact]
    public void FileSizeRollingAndRetention_DoNotDeleteOtherStreamsOrUnrelatedFiles()
    {
        var settings = new FileLoggingSettings { Directory = root, FileSizeLimitBytes = 1048576, RetainedFileCount = 2 };
        var unrelated = Path.Combine(root, "keep.txt");
        File.WriteAllText(unrelated, "preserve");
        using (var desktop = FileLoggerFactory.Create(settings, FileLogStream.Desktop))
            desktop.Information("preserve desktop stream");
        using (var logger = FileLoggerFactory.Create(settings, FileLogStream.ApiCollection))
        {
            var large = new string('x', 750000);
            for (var i = 0; i < 8; i++)
                logger.Information("Chunk {Index} {Content}", i, large);
        }

        var files = Directory.GetFiles(root, "api-collection*.log");
        Assert.Equal(2, files.Length);
        Assert.Contains(files, file => File.ReadAllText(file).Contains("Chunk 7", StringComparison.Ordinal));
        Assert.True(File.Exists(unrelated));
        Assert.Single(Directory.GetFiles(root, "desktop*.log"));
    }

    private sealed class Factory(DbContextOptions<YTSDbContext> options) : IDbContextFactory<YTSDbContext>
    {
        public YTSDbContext CreateDbContext() => new(options);
    }

    [Fact]
    public async Task HostStartupUsesBootstrapUntilSettingsSaved_ThenUsesPersistedSnapshot()
    {
        var path = Path.Combine(root, "test.sqlite");
        var connection = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        var bootstrapPath = Path.Combine(root, "boot.log");
        var bootSettings = new FileLoggingSettings();
        using (var logger = FileLoggerFactory.SelectHostLogger(connection,
            FileLoggerFactory.Create(bootSettings, FileLogStream.Api, bootstrapPath), FileLogStream.Api))
            logger.Information("before database");
        Assert.False(File.Exists(path));
        Assert.Contains("before database", File.ReadAllText(Assert.Single(Directory.GetFiles(root, "boot*.log"))));

        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using (var db = new YTSDbContext(options)) await db.Database.MigrateAsync();
        var settingsService = new ApplicationSettingsService(new Factory(options));
        var configuredDirectory = Path.Combine(root, "configured");
        var settings = new ApplicationSettings { Logging = new FileLoggingSettings { Directory = configuredDirectory, MinimumLevel = FileLogLevel.Debug } };
        Assert.NotNull(await settingsService.SaveAsync(settings, 0));

        using (var logger = FileLoggerFactory.SelectHostLogger(connection,
            FileLoggerFactory.Create(bootSettings, FileLogStream.Api, bootstrapPath), FileLogStream.Api))
            logger.Debug("persisted-debug-marker");
        Assert.Contains("persisted-debug-marker", File.ReadAllText(Assert.Single(Directory.GetFiles(configuredDirectory, "api*.log"))));
        Assert.DoesNotContain("persisted-debug-marker", File.ReadAllText(Assert.Single(Directory.GetFiles(root, "boot*.log"))));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
