using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;

namespace YifyCommon.Services;

public sealed class ApplicationSettingsService(IDbContextFactory<YTSDbContext> contexts)
{
    private const int SingletonId = 1;
    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public async Task<SettingsSnapshot> GetAsync(CancellationToken token = default)
    {
        await using var db = await contexts.CreateDbContextAsync(token);
        var row = await db.ApplicationSettings.AsNoTracking().SingleOrDefaultAsync(r => r.Id == SingletonId, token);
        return ToSnapshot(row);
    }

    public async Task<SettingsSnapshot> GetExecutionSnapshotAsync(CancellationToken token = default)
    {
        var snapshot = await GetAsync(token);
        snapshot.Settings.EnsureValid(forExecution: true);
        return snapshot;
    }

    // Null result indicates stale revision. SQLite transaction serializes the read/modify/write
    // sequence across both hosts; the revision also guards against stale UI edits.
    public async Task<SettingsSnapshot?> SaveAsync(ApplicationSettings settings, long expectedRevision,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (expectedRevision < 0) throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        settings.EnsureValid();
        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var row = await db.ApplicationSettings.SingleOrDefaultAsync(r => r.Id == SingletonId, token);
        var current = ToSnapshot(row);
        if (current.Revision != expectedRevision) return null;
        if (row is null)
        {
            row = new ApplicationSettingsRow { Id = SingletonId, SchemaVersion = SchemaVersion };
            db.ApplicationSettings.Add(row);
        }
        row.Revision = checked(expectedRevision + 1);
        row.UpdatedAt = DateTime.UtcNow;
        row.Payload = JsonSerializer.Serialize(settings, JsonOptions);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new SettingsSnapshot(row.Revision, row.UpdatedAt, settings);
    }

    internal static SettingsSnapshot ToSnapshot(ApplicationSettingsRow? row)
    {
        if (row is null) return new SettingsSnapshot(0, null, new ApplicationSettings());
        if (row.SchemaVersion != SchemaVersion)
            throw new InvalidOperationException("Unsupported application settings schema version.");
        try
        {
            var settings = JsonSerializer.Deserialize<ApplicationSettings>(row.Payload, JsonOptions)
                ?? throw new InvalidOperationException("Stored application settings are empty.");
            settings.EnsureValid();
            return new SettingsSnapshot(row.Revision, DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc), settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Stored application settings are invalid JSON; no defaults were substituted.", ex);
        }
    }
}
