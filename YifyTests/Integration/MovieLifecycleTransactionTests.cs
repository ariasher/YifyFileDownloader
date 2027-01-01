using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Persistence;
using YifyCommon.Repositories;
using YifyCommon.Services;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public class MovieLifecycleTransactionTests
{
    [Fact]
    public async Task CascadeFailure_RollsBackParentAndChild()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using var db = new YTSDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var movie = MovieFixture.Create(101, "Atomic lifecycle");
        MovieFixture.AttachTorrent(movie);
        db.Add(movie);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER fixture_reject_cascade BEFORE UPDATE ON TORRENT_DETAILS
            WHEN NEW.DELETED_BY_MOVIE = 1
            BEGIN SELECT RAISE(ABORT, 'Fixture cascade failure'); END;
            """);
        var service = new MovieDetailsService(new RepositoryContainer<MovieDetails>(
            new Repository<MovieDetails>(db), new RepositoryAsync<MovieDetails>(db),
            new RepositoryQueryable<MovieDetails>(db)), db);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            service.ChangeLifecycleAsync(movie.Id, MetadataLifecycleAction.SoftDelete));

        db.ChangeTracker.Clear();
        var persisted = await db.MovieDetails.Include(movie => movie.Torrents).SingleAsync();
        Assert.Null(persisted.DeletedAt);
        Assert.Equal(movie.UpdatedAt, persisted.UpdatedAt);
        var torrent = Assert.Single(persisted.Torrents);
        Assert.Null(torrent.DeletedAt);
        Assert.False(torrent.DeletedByMovie);
    }
}
