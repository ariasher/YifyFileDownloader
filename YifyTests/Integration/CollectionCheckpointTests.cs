using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Collection;
using YifyCommon.Exceptions;
using YifyCommon.Logging;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Services;

namespace YifyTests.Integration;

public sealed class CollectionCheckpointTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "YifyCheckpointTests", Guid.NewGuid().ToString("N"));

    public CollectionCheckpointTests() => Directory.CreateDirectory(root);

    private sealed class Factory(DbContextOptions<YTSDbContext> options) : IDbContextFactory<YTSDbContext>
    {
        public YTSDbContext CreateDbContext() => new(options);
    }

    private async Task<Factory> CreateDatabase()
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(root, "checkpoint.sqlite"), ForeignKeys = true, Pooling = false
        }.ToString();
        var factory = new Factory(new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options);
        await using var db = factory.CreateDbContext();
        await db.Database.MigrateAsync();
        return factory;
    }

    private SettingsSnapshot Settings => new(0, null, new ApplicationSettings
    {
        Collection = new CollectionSettings
        {
            Endpoint = "https://example.invalid/original", PageSize = 2, DelayMilliseconds = 0
        },
        Logging = new FileLoggingSettings { Directory = root }
    });

    private static ExternalMovie Movie(int id) => new()
    {
        Id = id, Title = "Fixture", EnglishTitle = "Fixture", LongTitle = "Fixture",
        Url = "https://example.invalid/movie", ImdbCode = "fixture", Year = 2024,
        Rating = 8, Runtime = 90, Language = "en", Genres = ["Drama"],
        Torrents = [new ExternalTorrent { Url = "https://example.invalid/torrent", Quality = "1080p", Type = "fixture", Hash = "duplicate" }]
    };

    private static ExternalMoviePage Page(int page, long total, params int[] ids) => new(
        page, 2, total, $"page={page}", "{\"synthetic\":true}", ids.Select(Movie).ToList());

    private sealed class ClientFactory(Func<int, ExternalMoviePage> next) : IExternalMetadataClientFactory
    {
        public ConcurrentQueue<int> Requests { get; } = new();
        public CollectionSettings? ObservedSettings { get; private set; }
        public IExternalMetadataClient Create(CollectionSettings settings)
        {
            ObservedSettings = settings;
            return new Client(next, Requests);
        }

        private sealed class Client(Func<int, ExternalMoviePage> next, ConcurrentQueue<int> requests) : IExternalMetadataClient
        {
            public Task<ExternalMoviePage> FetchAsync(int page, CancellationToken token = default)
            {
                token.ThrowIfCancellationRequested();
                requests.Enqueue(page);
                return Task.FromResult(next(page));
            }
            public void Dispose() { }
        }
    }

    private static CollectionOrchestrator Runner(Factory factory, ClientFactory clients)
        => new(clients, new SqliteCollectionPageSink(factory), new SqliteFileExecutionLock(factory), new CollectionExecutionJournal(factory));

    private static async Task<CollectionExecutionRow> Read(Factory factory, Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.CollectionExecutions.AsNoTracking().SingleAsync(row => row.Id == id);
    }

    [Fact]
    public async Task InterruptedRunResumesNextUncommittedPageWithOriginalSettingsAndCounters()
    {
        var factory = await CreateDatabase();
        var journal = new CollectionExecutionJournal(factory);
        var sink = new SqliteCollectionPageSink(factory);
        Guid id;
        using (var lease = new SqliteFileExecutionLock(factory).TryAcquire())
        {
            Assert.NotNull(lease);
            var run = await journal.BeginAsync(Settings, CollectionSource.Recurring, null, default);
            id = run.Id;
            await sink.CommitAsync(Page(1, 3, 10, 10), run.Snapshot.Settings.Collection, run.StartedAt, default, id);
            // Simulate process loss after a committed page, before terminal status is recorded.
        }
        var prior = await Read(factory, id);
        Assert.Equal(CollectionExecutionState.Running, prior.State);
        Assert.Equal(2L, prior.NextPage);
        Assert.Equal(2L, prior.MoviesCommitted);

        var changed = Settings.Settings with { Collection = Settings.Settings.Collection with { Endpoint = "https://example.invalid/changed" } };
        Assert.NotNull(await new ApplicationSettingsService(factory).SaveAsync(changed, 0));
        var clients = new ClientFactory(page => Page(page, 3, 10));
        var result = await Runner(factory, clients).ResumeInterruptedAsync(id, FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Completed, result.Outcome);
        Assert.Equal(id, result.ExecutionId);
        Assert.Equal(new[] { 2 }, clients.Requests.ToArray());
        Assert.Equal("https://example.invalid/original", clients.ObservedSettings!.Endpoint);
        Assert.Equal(3L, result.MoviesCommitted);
        Assert.Equal(2L, result.PagesCommitted);
        var final = await Read(factory, id);
        Assert.Equal(CollectionExecutionState.Completed, final.State);
        Assert.Equal(CollectionSource.Recurring, final.Source);
        Assert.Equal(3L, final.NextPage);
        Assert.False(final.HasMore);
        Assert.NotNull(final.FinishedAt);
        await using var db = factory.CreateDbContext();
        Assert.Equal(3, await db.MovieDetails.CountAsync());
        Assert.Equal(2, await db.APIs.CountAsync());
    }

    private sealed class InlineProgress(Action<CollectionProgress> callback) : IProgress<CollectionProgress>
    {
        public void Report(CollectionProgress value) => callback(value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PauseHoldsLockAndCheckpoint_ResumeOrStopIsHonored(bool resume)
    {
        var factory = await CreateDatabase();
        using var control = new CollectionRunControl();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var clients = new ClientFactory(page => page == 1 ? Page(1, 3, 10, 11) : Page(2, 3, 12));
        var runner = Runner(factory, clients);
        var task = runner.RunAsync(Settings, FileLogStream.ApiCollection,
            new InlineProgress(p => { if (p.Page == 1) control.RequestPause(); }),
            timeout.Token, control, CollectionSource.OneTime);
        try
        {
            while (control.ExecutionId is null && !task.IsCompleted)
                await Task.Delay(20, timeout.Token);
            Guid id = control.ExecutionId ?? throw new InvalidOperationException("Execution did not start.");
            while ((await Read(factory, id)).State != CollectionExecutionState.Paused)
                await Task.Delay(20, timeout.Token);
            var paused = await Read(factory, id);
            Assert.Equal(2L, paused.NextPage);
            Assert.Equal(2L, paused.MoviesCommitted);
            Assert.Equal(new[] { 1 }, clients.Requests.ToArray());
            Assert.Null(new SqliteFileExecutionLock(factory).TryAcquire());

            if (resume) Assert.True(control.Resume());
            else Assert.True(control.RequestStop());

            var result = await task.WaitAsync(timeout.Token);
            Assert.Equal(resume ? CollectionOutcome.Completed : CollectionOutcome.Cancelled, result.Outcome);
            var final = await Read(factory, id);
            Assert.Equal(resume ? CollectionExecutionState.Completed : CollectionExecutionState.Cancelled, final.State);
            Assert.Equal(resume ? 3L : 2L, final.MoviesCommitted);
            Assert.Equal(resume ? new[] { 1, 2 } : new[] { 1 }, clients.Requests.ToArray());
            using var recovered = new SqliteFileExecutionLock(factory).TryAcquire();
            Assert.NotNull(recovered);
        }
        finally
        {
            if (!task.IsCompleted) { control.RequestStop(); await task; }
        }
    }

    [Fact]
    public async Task FailedPageCannotAdvanceDurableCheckpointAndTerminalFailureCannotBeResumed()
    {
        var factory = await CreateDatabase();
        var journal = new CollectionExecutionJournal(factory);
        var sink = new SqliteCollectionPageSink(factory);
        Guid id;
        using (var lease = new SqliteFileExecutionLock(factory).TryAcquire())
        {
            Assert.NotNull(lease);
            var run = await journal.BeginAsync(Settings, CollectionSource.OneTime, null, default);
            id = run.Id;
            await sink.CommitAsync(Page(1, 3, 10, 11), run.Snapshot.Settings.Collection, run.StartedAt, default, id);
            await using (var db = factory.CreateDbContext())
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE TRIGGER fail_checkpoint BEFORE INSERT ON MOVIE_DETAILS
                    WHEN NEW.MOVIE_ID = 12 BEGIN SELECT RAISE(ABORT, 'fixture'); END;
                    """);
            await Assert.ThrowsAsync<DbUpdateException>(() => sink.CommitAsync(Page(2, 3, 12), run.Snapshot.Settings.Collection, run.StartedAt, default, id));
            var unchanged = await Read(factory, id);
            Assert.Equal(2L, unchanged.NextPage);
            Assert.Equal(1L, unchanged.PagesCommitted);
            Assert.Equal(2L, unchanged.MoviesCommitted);
            await journal.FinishAsync(id, CollectionOutcome.Failed, "Synthetic failure.");
        }
        var clients = new ClientFactory(_ => throw new InvalidOperationException("Failed runs must not resume."));
        var result = await Runner(factory, clients).ResumeInterruptedAsync(id, FileLogStream.ApiCollection);
        Assert.Equal(CollectionOutcome.Failed, result.Outcome);
        Assert.Empty(clients.Requests);
        Assert.Equal(CollectionExecutionState.Failed, (await Read(factory, id)).State);
        await using var read = factory.CreateDbContext();
        Assert.Equal(2, await read.MovieDetails.CountAsync());
        Assert.Single(await read.APIs.ToListAsync());
    }

    [Fact]
    public async Task CrashAfterLastPageCommitRecoversAsCompletedWithoutRefetch()
    {
        var factory = await CreateDatabase();
        var journal = new CollectionExecutionJournal(factory);
        Guid id;
        using (var lease = new SqliteFileExecutionLock(factory).TryAcquire())
        {
            Assert.NotNull(lease);
            var run = await journal.BeginAsync(Settings, CollectionSource.Desktop, null, default);
            id = run.Id;
            await new SqliteCollectionPageSink(factory).CommitAsync(Page(1, 1, 10), run.Snapshot.Settings.Collection, run.StartedAt, default, id);
        }
        using (var lease = new SqliteFileExecutionLock(factory).TryAcquire())
        {
            Assert.NotNull(lease);
            await journal.RecoverAbandonedAsync();
        }
        var final = await Read(factory, id);
        Assert.Equal(CollectionExecutionState.Completed, final.State);
        Assert.Equal(1L, final.MoviesCommitted);
        Assert.False(final.HasMore);
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
