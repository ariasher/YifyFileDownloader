using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Persistence;
using YifyCommon.Repositories;
using YifyCommon.Services;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public class RepositoryUnitOfWorkTests
{
    private static DbContextOptions<YTSDbContext> Options(SqliteConnection connection) =>
        new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;

    [Fact]
    public async Task SyncAndAsyncRepositories_ShareSingleCommitAndNoEagerTransaction()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var movies = new Repository<MovieDetails>(db);
        var logs = new RepositoryAsync<InstanceLogs>(db);
        movies.Add(MovieFixture.Create(100, "First"));
        await logs.AddAsync(new InstanceLogs { IsActive = true, IsSuccess = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });

        Assert.Null(db.Database.CurrentTransaction);
        Assert.True(await logs.CommitAsync());
        Assert.False(movies.Commit());
        Assert.Equal(1, await db.MovieDetails.CountAsync());
        Assert.Equal(1, await db.InstanceLogs.CountAsync());
    }

    [Fact]
    public async Task Rollback_DiscardsPendingWritesWithoutUndoingCommittedRecords()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var repository = new Repository<MovieDetails>(db);
        repository.Add(MovieFixture.Create(100, "Committed"));
        Assert.True(repository.Commit());
        repository.Add(MovieFixture.Create(200, "Discarded"));
        await new RepositoryAsync<MovieDetails>(db).RollbackAsync();

        Assert.False(repository.Commit());
        Assert.Equal("Committed", (await db.MovieDetails.SingleAsync()).Title);
    }

    [Fact]
    public async Task FailedCommit_IsAtomicAndDoesNotLeavePendingChanges()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var movies = new Repository<MovieDetails>(db);
        var torrents = new RepositoryAsync<TorrentDetails>(db);
        movies.Add(MovieFixture.Create(100, "Uncommitted"));
        await torrents.AddAsync(new TorrentDetails
        {
            MovieId = 9999, Hash = "fixture", URL = "https://example.invalid",
            Quality = "1080p", Type = "fixture", IsActive = true,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => torrents.CommitAsync());
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Empty(await db.MovieDetails.ToListAsync());

        movies.Add(MovieFixture.Create(200, "Next unit of work"));
        Assert.True(movies.Commit());
        Assert.Equal("Next unit of work", (await db.MovieDetails.SingleAsync()).Title);
    }

    [Fact]
    public async Task Commit_DoesNotCompleteCallerOwnedTransaction()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var repository = new Repository<MovieDetails>(db);
        repository.Add(MovieFixture.Create(100, "Transactional"));
        Assert.True(repository.Commit());
        Assert.Same(transaction, db.Database.CurrentTransaction);
        await transaction.RollbackAsync();

        await using var readDb = new YTSDbContext(Options(connection));
        Assert.Empty(await readDb.MovieDetails.ToListAsync());
    }

    [Fact]
    public async Task Queries_AreDetachedAndPageTiesByPrimaryKey()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();
        var first = MovieFixture.Create(100, "Same");
        var second = MovieFixture.Create(200, "Same");
        var hidden = MovieFixture.Create(300, "Same", isActive: false);
        MovieFixture.AttachTorrent(first);
        db.AddRange(first, second, hidden);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = new QueryableService<MovieDetails>(new RepositoryQueryable<MovieDetails>(db));
        var page1 = await service.GetAllActiveAsync(1, 1, DataOrder.Ascending, x => x.Title);
        var page2 = await service.GetAllActiveAsync(1, 2, DataOrder.Ascending, x => x.Title);
        var descending = service.GetAllActive(1, 1, DataOrder.Descending, x => x.Title);
        var detail = await service.GetAsync(first.Id, x => x.Torrents);

        Assert.Equal(first.Id, Assert.Single(page1).Id);
        Assert.Equal(second.Id, Assert.Single(page2).Id);
        Assert.Equal(second.Id, Assert.Single(descending).Id);
        Assert.Single(detail.Torrents);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Empty(await service.GetAllActiveAsync(100, int.MaxValue));
        Assert.Equal(3, (await service.GetAllAsync()).Count());
    }

    [Fact]
    public async Task DetachedRead_CanBeUpdatedThroughService()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var service = new Service<MovieDetails>(new RepositoryContainer<MovieDetails>(
            new Repository<MovieDetails>(db), new RepositoryAsync<MovieDetails>(db),
            new RepositoryQueryable<MovieDetails>(db)));
        var movie = MovieFixture.Create(100, "Before");
        await service.AddRecordAsync(movie);
        Assert.Empty(db.ChangeTracker.Entries());

        var detached = await service.GetAsync(movie.Id);
        detached.Title = "After";
        await service.UpdateRecordAsync(detached);

        Assert.Equal("After", (await db.MovieDetails.AsNoTracking().SingleAsync()).Title);
    }
}
