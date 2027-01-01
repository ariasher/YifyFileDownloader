using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Persistence;

namespace YifyCommon.Collection;

public interface ICollectionExecutionLock
{
    // Null means another execution owns the lock. Other I/O errors fail closed.
    IDisposable? TryAcquire(CancellationToken token = default);
}

// Same local SQLite path => same lock file. The open OS handle is the ownership,
// not the file's existence or a time-based lease.
public sealed class SqliteFileExecutionLock(IDbContextFactory<YTSDbContext> contexts) : ICollectionExecutionLock
{
    public IDisposable? TryAcquire(CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        using var db = contexts.CreateDbContext();
        var connection = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
        if (!Path.IsPathFullyQualified(connection.DataSource))
            throw new InvalidOperationException("Collection requires an absolute local SQLite database path.");

        var file = new FileInfo(Path.GetFullPath(connection.DataSource));
        if (!file.Exists)
            throw new InvalidOperationException("The configured database must exist before collection.");
        // Resolve a direct file symlink when possible; both hosts must still use the same verified
        // database path (directory aliases/hard links and remote filesystems are unsupported).
        var databasePath = file.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? file.FullName;
        var lockPath = databasePath + ".collection.lock";

        try
        {
            // Never truncate or delete the lock file, including on release. This avoids unlink/recreate races.
            var handle = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (token.IsCancellationRequested)
            {
                handle.Dispose();
                token.ThrowIfCancellationRequested();
            }
            return handle;
        }
        catch (IOException ex) when (IsSharingConflict(ex))
        {
            return null;
        }
    }

    private static bool IsSharingConflict(IOException ex)
    {
        // Windows sharing/lock violations, plus Unix EAGAIN for advisory file locking.
        // Do not treat disk, path, access, or other errors as an ordinary busy result.
        var code = ex.HResult & 0xffff;
        return code is 32 or 33 || (!OperatingSystem.IsWindows() && code == 11);
    }
}
