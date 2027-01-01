using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Models.DataModels;
using YifyCommon.Persistence;
using YifyCommon.Repositories;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public class MetadataSchemaTests
{
    private static DbContextOptions<YTSDbContext> Options(SqliteConnection connection) =>
        new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;

    [Fact]
    public async Task ActiveQueries_ExcludeDeletedRecordsEvenWhenActive()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var live = MovieFixture.Create(1, "Live");
        var deleted = MovieFixture.Create(2, "Deleted");
        deleted.DeletedAt = DateTime.UtcNow;
        var liveTorrent = MovieFixture.AttachTorrent(live);
        var deletedTorrent = MovieFixture.AttachTorrent(deleted);
        deletedTorrent.DeletedAt = deleted.DeletedAt;
        db.AddRange(live, deleted);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var movieQuery = new RepositoryQueryable<MovieDetails>(db);
        var torrentQuery = new RepositoryQueryable<TorrentDetails>(db);
        Assert.Equal(live.Id, (await movieQuery.GetAll(false).SingleAsync()).Id);
        Assert.Equal(liveTorrent.Id, (await torrentQuery.GetAll(false).SingleAsync()).Id);
        Assert.Equal(2, await movieQuery.GetAll(true).CountAsync());
        Assert.Equal(2, await torrentQuery.GetAll(true).CountAsync());
    }

    [Fact]
    public async Task HardDelete_IsRejectedForMovieAndTorrentMetadata()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var standalone = MovieFixture.Create(1, "Standalone");
        var withTorrent = MovieFixture.Create(2, "With torrent");
        var torrent = MovieFixture.AttachTorrent(withTorrent);
        db.AddRange(standalone, withTorrent);
        await db.SaveChangesAsync();

        db.Remove(standalone);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();

        db.Remove(torrent);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        Assert.Equal(2, await db.MovieDetails.CountAsync());
        Assert.Equal(1, await db.TorrentDetails.CountAsync());
    }

    [Fact]
    public async Task IdentityAndDuplicateReviewIndexes_AreNonUniqueAndForeignKeyRestrictsDelete()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var first = MovieFixture.Create(1, "First");
        var second = MovieFixture.Create(1, "Duplicate");
        MovieFixture.AttachTorrent(first);
        MovieFixture.AttachTorrent(second);
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.ImdbCode, second.ImdbCode);
        Assert.Equal(2, await db.TorrentDetails.CountAsync(x => x.Hash == "fixture-hash"));

        var movieType = db.Model.FindEntityType(typeof(MovieDetails))!;
        var torrentType = db.Model.FindEntityType(typeof(TorrentDetails))!;
        Assert.Contains(movieType.GetIndexes(), index => !index.IsUnique &&
            index.Properties.Select(prop => prop.Name).SequenceEqual(new[] { nameof(MovieDetails.ImdbCode) }));
        Assert.Contains(torrentType.GetIndexes(), index => !index.IsUnique &&
            index.Properties.Select(prop => prop.Name).SequenceEqual(new[] { nameof(TorrentDetails.Hash) }));
        Assert.Equal(DeleteBehavior.Restrict, Assert.Single(torrentType.GetForeignKeys()).DeleteBehavior);

        // Bypass only the EF change tracker in the isolated fixture to verify the FK.
        // The production migration must apply the same restrictive FK before deployment.
        await Assert.ThrowsAsync<SqliteException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM MOVIE_DETAILS WHERE ID = {first.Id}"));
        Assert.Equal(2, await db.MovieDetails.CountAsync());
    }
    [Fact]
    public async Task CascadeProvenance_RequiresDeletedTimestampAndPreservesActivation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        await using var db = new YTSDbContext(Options(connection));
        await db.Database.EnsureCreatedAsync();

        var movie = MovieFixture.Create(1, "Parent");
        var torrent = MovieFixture.AttachTorrent(movie);
        torrent.IsActive = false;
        db.Add(movie);
        await db.SaveChangesAsync();
        Assert.False(torrent.DeletedByMovie);

        torrent.DeletedByMovie = true;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        torrent.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var saved = await db.TorrentDetails.SingleAsync();
        Assert.True(saved.DeletedByMovie);
        Assert.NotNull(saved.DeletedAt);
        Assert.False(saved.IsActive == true);
    }
}
