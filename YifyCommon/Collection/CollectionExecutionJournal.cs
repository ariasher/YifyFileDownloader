using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using YifyCommon.Exceptions;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;

namespace YifyCommon.Collection;

public enum CollectionSource { Desktop = 0, Recurring = 1, OneTime = 2 }
public enum CollectionExecutionState { Running = 0, Paused = 1, Completed = 2, Cancelled = 3, Failed = 4, Interrupted = 5 }

public sealed record ExecutionCheckpoint(Guid Id, CollectionSource Source, DateTime StartedAt, SettingsSnapshot Snapshot,
    long NextPage, long PagesCommitted, long MoviesCommitted, long TorrentsCommitted, bool HasMore);

public interface ICollectionExecutionJournal
{
    // The caller must hold the shared execution lock across all journal operations.
    Task<ExecutionCheckpoint> BeginAsync(SettingsSnapshot? snapshot, CollectionSource source, Guid? resumeId, CancellationToken token);
    Task SetPausedAsync(Guid id, bool paused, CancellationToken token);
    Task FinishAsync(Guid id, CollectionOutcome outcome, string? error);
}

public sealed class CollectionExecutionJournal(IDbContextFactory<YTSDbContext> contexts) : ICollectionExecutionJournal
{
    private const int SettingsSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public async Task<ExecutionCheckpoint> BeginAsync(SettingsSnapshot? snapshot, CollectionSource source,
        Guid? resumeId, CancellationToken token)
    {
        if (resumeId is null)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            snapshot.Settings.EnsureValid(forExecution: true);
            if (snapshot.Revision < 0 || !Enum.IsDefined(source)) throw new ArgumentException("Invalid execution settings or source.");
        }
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var now = DateTime.UtcNow;
        // With exclusive OS ownership, any remaining Running/Paused rows have no live owner.
        await RecoverAsync(db, now, token);
        CollectionExecutionRow row;
        if (resumeId is Guid id)
        {
            row = await db.CollectionExecutions.SingleOrDefaultAsync(run => run.Id == id, token)
                ?? throw new ApiException("Execution checkpoint not found.");
            if (row.State != CollectionExecutionState.Interrupted || !row.HasMore)
                throw new ApiException("Only an interrupted execution with uncommitted pages can be resumed.");
            ReadCheckpoint(row).Snapshot.Settings.EnsureValid(forExecution: true);
            row.State = CollectionExecutionState.Running;
            row.UpdatedAt = now;
            row.FinishedAt = null;
            row.Error = null;
        }
        else
        {
            row = new CollectionExecutionRow
            {
                Id = Guid.NewGuid(), Source = source, State = CollectionExecutionState.Running,
                StartedAt = now, UpdatedAt = now,
                SettingsRevision = snapshot!.Revision, SettingsUpdatedAt = snapshot.UpdatedAt,
                SettingsSchemaVersion = SettingsSchemaVersion, SettingsJson = JsonSerializer.Serialize(snapshot.Settings, JsonOptions),
                NextPage = snapshot.Settings.Collection.StartPage, HasMore = true
            };
            db.CollectionExecutions.Add(row);
        }
        await db.SaveChangesAsync(token);
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
        return ReadCheckpoint(row);
    }

    // Startup/status reconciliation may call this only after acquiring the same execution lock.
    public async Task RecoverAbandonedAsync(CancellationToken token = default)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await RecoverAsync(db, DateTime.UtcNow, token);
        await db.SaveChangesAsync(token);
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
    }

    private static async Task RecoverAsync(YTSDbContext db, DateTime now, CancellationToken token)
    {
        var abandoned = await db.CollectionExecutions.Where(run =>
            run.State == CollectionExecutionState.Running || run.State == CollectionExecutionState.Paused).ToListAsync(token);
        foreach (var row in abandoned)
        {
            row.State = row.HasMore ? CollectionExecutionState.Interrupted : CollectionExecutionState.Completed;
            row.Error = row.HasMore ? "Previous execution ended before its next page was committed." : null;
            row.UpdatedAt = now;
            row.FinishedAt = now;
        }
    }

    public async Task SetPausedAsync(Guid id, bool paused, CancellationToken token)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        var row = await db.CollectionExecutions.SingleAsync(run => run.Id == id, token);
        var expected = paused ? CollectionExecutionState.Running : CollectionExecutionState.Paused;
        if (row.State != expected || !row.HasMore) throw new InvalidOperationException("Invalid pause transition.");
        row.State = paused ? CollectionExecutionState.Paused : CollectionExecutionState.Running;
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
    }

    public async Task FinishAsync(Guid id, CollectionOutcome outcome, string? error)
    {
        await using var db = await contexts.CreateDbContextAsync();
        var row = await db.CollectionExecutions.SingleAsync(run => run.Id == id);
        if (row.State is not (CollectionExecutionState.Running or CollectionExecutionState.Paused))
            throw new InvalidOperationException("Execution is already terminal.");
        row.State = outcome switch
        {
            CollectionOutcome.Completed when !row.HasMore => CollectionExecutionState.Completed,
            CollectionOutcome.Cancelled => CollectionExecutionState.Cancelled,
            CollectionOutcome.Failed => CollectionExecutionState.Failed,
            _ => throw new InvalidOperationException("Invalid completion transition.")
        };
        if (error?.Length > 500) error = "Collection failed; inspect the application log.";
        row.Error = error;
        row.UpdatedAt = DateTime.UtcNow;
        row.FinishedAt = row.UpdatedAt;
        await db.SaveChangesAsync();
    }

    public static ExecutionCheckpoint ReadCheckpoint(CollectionExecutionRow row)
    {
        if (row.SettingsSchemaVersion != SettingsSchemaVersion)
            throw new ApiException("Unsupported execution settings schema.");
        var settings = JsonSerializer.Deserialize<ApplicationSettings>(row.SettingsJson, JsonOptions)
            ?? throw new ApiException("Execution settings are missing.");
        settings.EnsureValid(forExecution: true);
        return new(row.Id, row.Source, DateTime.SpecifyKind(row.StartedAt, DateTimeKind.Utc),
            new SettingsSnapshot(row.SettingsRevision,
                row.SettingsUpdatedAt is DateTime updated ? DateTime.SpecifyKind(updated, DateTimeKind.Utc) : null, settings),
            row.NextPage, row.PagesCommitted, row.MoviesCommitted, row.TorrentsCommitted, row.HasMore);
    }
}
