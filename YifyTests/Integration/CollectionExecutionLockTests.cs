using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Collection;
using YifyCommon.Persistence;

namespace YifyTests.Integration;

public sealed class CollectionExecutionLockTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "YifyLockTests", Guid.NewGuid().ToString("N"));

    public CollectionExecutionLockTests() => Directory.CreateDirectory(root);

    private sealed class Factory(DbContextOptions<YTSDbContext> options) : IDbContextFactory<YTSDbContext>
    {
        public YTSDbContext CreateDbContext() => new(options);
    }

    private static SqliteFileExecutionLock LockFor(string database)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = database, Mode = SqliteOpenMode.ReadWrite, Pooling = false
        }.ToString();
        return new(new Factory(new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options));
    }

    private string CreateDatabaseFile(string name)
    {
        // File ownership test only: no schema or database writes.
        var path = Path.Combine(root, name);
        using (File.Create(path)) { }
        return path;
    }

    [Fact]
    public void IndependentHostsCannotAcquireSameDatabaseUntilReleased()
    {
        var database = CreateDatabaseFile("shared.sqlite");
        var otherDatabase = CreateDatabaseFile("other.sqlite");
        var api = LockFor(database);
        var desktop = LockFor(Path.Combine(root, ".", "shared.sqlite"));
        using (var first = api.TryAcquire())
        {
            Assert.NotNull(first);
            Assert.Null(desktop.TryAcquire());
            using var independent = LockFor(otherDatabase).TryAcquire();
            Assert.NotNull(independent);
        }
        Assert.True(File.Exists(database + ".collection.lock"));
        using var second = desktop.TryAcquire();
        Assert.NotNull(second);
        Assert.Null(api.TryAcquire());
    }

    [Fact]
    public void MissingDatabaseAndCancelledAcquisitionDoNotCreateFiles()
    {
        var missing = Path.Combine(root, "missing.sqlite");
        Assert.Throws<InvalidOperationException>(() => LockFor(missing).TryAcquire());
        Assert.False(File.Exists(missing));
        Assert.False(File.Exists(missing + ".collection.lock"));
        var database = CreateDatabaseFile("cancelled.sqlite");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => LockFor(database).TryAcquire(cancellation.Token));
        Assert.False(File.Exists(database + ".collection.lock"));
    }

    [Fact]
    public async Task WindowsChildProcessCrashReleasesHandleWithoutDeletingLockFile()
    {
        // The production desktop host and feature CI are Windows. Other platforms exercise
        // independent-handle exclusion above; this test uses Windows PowerShell as an OS process.
        if (!OperatingSystem.IsWindows()) return;
        var database = CreateDatabaseFile("cross-process.sqlite");
        var path = database + ".collection.lock";
        var script = """
            $ErrorActionPreference = 'Stop'
            $stream = [System.IO.File]::Open($env:YIFY_TEST_LOCK, [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
            try {
                [Console]::WriteLine('LOCKED')
                [Console]::Out.Flush()
                [Console]::ReadLine() | Out-Null
            } finally { $stream.Dispose() }
            """;
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, RedirectStandardInput = true
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-NonInteractive");
        info.ArgumentList.Add("-EncodedCommand");
        info.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        info.Environment["YIFY_TEST_LOCK"] = path;

        using var child = Process.Start(info) ?? throw new InvalidOperationException("Unable to start isolated lock holder.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            Assert.Equal("LOCKED", await child.StandardOutput.ReadLineAsync(timeout.Token));
            Assert.Null(LockFor(database).TryAcquire());
            // Terminate only the synthetic child without invoking its finally block.
            child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync(timeout.Token);
            Assert.True(File.Exists(path));
            using var recovered = LockFor(database).TryAcquire();
            Assert.NotNull(recovered);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
                await child.WaitForExitAsync();
            }
        }
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
