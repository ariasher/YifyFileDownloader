using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Services;

namespace YifyTests.Integration;

public sealed class ApplicationSettingsServiceTests
{
    private sealed class ContextFactory(DbContextOptions<YTSDbContext> options) : IDbContextFactory<YTSDbContext>
    {
        public YTSDbContext CreateDbContext() => new(options);
    }

    private sealed class Database : IAsyncDisposable
    {
        private readonly string directory = Path.Combine(Path.GetTempPath(), "YifySettingsTests", Guid.NewGuid().ToString("N"));
        public IDbContextFactory<YTSDbContext> Factory { get; }
        public ApplicationSettingsService Service => new(Factory);

        public Database()
        {
            Directory.CreateDirectory(directory);
            var connection = new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(directory, "settings.db"), ForeignKeys = true, Pooling = false
            }.ToString();
            Factory = new ContextFactory(new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options);
        }

        public async Task InitializeAsync()
        {
            await using var db = Factory.CreateDbContext();
            await db.Database.MigrateAsync();
        }

        public ValueTask DisposeAsync()
        {
            Directory.Delete(directory, recursive: true);
            return ValueTask.CompletedTask;
        }
    }

    private static ApplicationSettings Configured() => new()
    {
        Collection = new CollectionSettings { Endpoint = "https://example.invalid/metadata" }
    };

    [Fact]
    public async Task DefaultIsSafeAndUnconfigured_StorePersistsAcrossContexts()
    {
        await using var database = new Database();
        await database.InitializeAsync();
        var defaults = await database.Service.GetAsync();
        Assert.Equal(0L, defaults.Revision);
        Assert.Null(defaults.UpdatedAt);
        Assert.False(defaults.Settings.Collection.BypassTlsValidation);
        Assert.Empty(defaults.Settings.Validate());
        await Assert.ThrowsAsync<ValidationException>(() => database.Service.GetExecutionSnapshotAsync());

        var saved = await database.Service.SaveAsync(Configured(), 0);
        Assert.NotNull(saved);
        Assert.Equal(1L, saved.Revision);
        var loaded = await database.Service.GetExecutionSnapshotAsync();
        Assert.Equal(saved, loaded);
        Assert.Equal(DateTimeKind.Utc, loaded.UpdatedAt!.Value.Kind);
    }

    [Fact]
    public async Task StaleEditsAndInvalidSettingsCannotOverwrite_ExecutionSnapshotIsImmutable()
    {
        await using var database = new Database();
        await database.InitializeAsync();
        var initial = Configured();
        Assert.NotNull(await database.Service.SaveAsync(initial, 0));
        var running = await database.Service.GetExecutionSnapshotAsync();

        var changed = initial with { Collection = initial.Collection with { DelayMilliseconds = 1000 } };
        var updated = await database.Service.SaveAsync(changed, running.Revision);
        Assert.NotNull(updated);
        Assert.Null(await database.Service.SaveAsync(initial, running.Revision));
        await Assert.ThrowsAsync<ValidationException>(() => database.Service.SaveAsync(
            changed with { Collection = changed.Collection with { PageSize = 51 } }, updated.Revision));
        var latest = await database.Service.GetExecutionSnapshotAsync();
        Assert.Equal(2L, latest.Revision);
        Assert.Equal(1000, latest.Settings.Collection.DelayMilliseconds);
        Assert.Equal(5000, running.Settings.Collection.DelayMilliseconds);
    }

    [Fact]
    public async Task ConcurrentWritesWithSameRevision_ExactlyOneSucceeds()
    {
        await using var database = new Database();
        await database.InitializeAsync();
        var tasks = new[]
        {
            Task.Run(() => database.Service.SaveAsync(Configured(), 0)),
            Task.Run(() => database.Service.SaveAsync(Configured() with { Collection = Configured().Collection with { MinimumRating = 7 } }, 0))
        };
        var results = await Task.WhenAll(tasks);
        Assert.Single(results.Where(result => result is not null));
        Assert.Equal(1L, (await database.Service.GetAsync()).Revision);
    }

    [Fact]
    public async Task CorruptStoredSettingsAreNotReplacedWithDefaults()
    {
        await using var database = new Database();
        await database.InitializeAsync();
        Assert.NotNull(await database.Service.SaveAsync(Configured(), 0));
        await using (var db = database.Factory.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE APPLICATION_SETTINGS SET PAYLOAD = 'invalid JSON'");
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.Service.GetAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.Service.SaveAsync(Configured(), 1));
    }

    [Fact]
    public async Task SettingsMigrationCanBeRolledBackAndReappliedOnIsolatedDatabase()
    {
        await using var database = new Database();
        await database.InitializeAsync();
        Assert.NotNull(await database.Service.SaveAsync(Configured(), 0));
        await using var db = database.Factory.CreateDbContext();
        await db.GetService<IMigrator>().MigrateAsync("20270102000000_MetadataLifecycle");
        Assert.DoesNotContain("20270102010000_ApplicationSettings", await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.Empty(await db.ApplicationSettings.ToListAsync());
        Assert.Equal(0L, (await database.Service.GetAsync()).Revision);
    }

    [Theory]
    [InlineData("file:///secret")]
    [InlineData("https://user:password@example.invalid")]
    [InlineData("https://example.invalid?token=secret")]
    [InlineData("https://example.invalid#fragment")]
    public void InvalidEndpointsAreRejected(string endpoint)
    {
        var value = Configured() with { Collection = Configured().Collection with { Endpoint = endpoint } };
        Assert.NotEmpty(value.Validate());
    }

    [Fact]
    public void InvalidLoggingAndCollectionCriteriaAreRejected()
    {
        var value = new ApplicationSettings
        {
            Collection = new CollectionSettings { MinimumRating = 11, Qualities = "All,720p", TimeoutSeconds = 0 },
            Logging = new FileLoggingSettings { Directory = "relative", RetainedFileCount = 0, FileSizeLimitBytes = 100 }
        };
        Assert.Equal(6, value.Validate().Count);
    }
}
