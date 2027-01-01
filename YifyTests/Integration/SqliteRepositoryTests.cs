using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Persistence;
using YifyCommon.Repositories;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public class SqliteRepositoryTests
{
    [Fact]
    public async Task Commit_PersistsMovieAndRelatedTorrent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;

        await using (var db = new YTSDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var movie = MovieFixture.Create(101, "Synthetic movie");
            MovieFixture.AttachTorrent(movie);
            var repository = new Repository<MovieDetails>(db);

            repository.Add(movie);

            Assert.True(repository.Commit());
        }

        await using var readDb = new YTSDbContext(options);
        var saved = await readDb.MovieDetails.Include(x => x.Torrents).SingleAsync();
        var torrent = Assert.Single(saved.Torrents);
        Assert.Equal(saved.Id, torrent.MovieId);
        Assert.Equal("fixture-hash", torrent.Hash);
    }

    [Fact]
    public async Task ActiveQuery_FiltersAndPaginatesInSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using var db = new YTSDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.MovieDetails.AddRange(
            MovieFixture.Create(1, "Alpha", rating: 6),
            MovieFixture.Create(2, "Bravo", rating: 8),
            MovieFixture.Create(3, "Hidden", isActive: false, rating: 9));
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var repository = new RepositoryQueryable<MovieDetails>(db);

        Assert.Equal(3, await repository.GetAll(true).CountAsync());
        Assert.Equal(2, await repository.GetAll(false).CountAsync());
        var results = await repository.GetAll(false, x => x.Rating >= 7)
            .ApplyDataOrder(DataOrder.Descending, x => x.Rating)
            .Paginate(page: 1, limit: 5)
            .ToListAsync();

        Assert.Equal("Bravo", Assert.Single(results).Title);
    }

    [Fact]
    public async Task DuplicateExternalIdentifiers_ArePreservedForManualReview()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using var db = new YTSDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.MovieDetails.AddRange(MovieFixture.Create(123, "Duplicate A"), MovieFixture.Create(123, "Duplicate B"));
        await db.SaveChangesAsync();

        var records = await db.MovieDetails.Where(x => x.MId == 123).ToListAsync();
        Assert.Equal(2, records.Count);
        Assert.Equal(2, records.Select(x => x.Id).Distinct().Count());
    }
}
