using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Collection;
using YifyCommon.Exceptions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public sealed class CollectionPagePersistenceTests
{
    private static readonly DateTime Time = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static CollectionSettings Settings => new()
    {
        Endpoint = "https://example.invalid/metadata", PageSize = 20, MinimumYear = 2000, MinimumRating = 5,
        Genre = MovieGenre.Drama, Qualities = "1080p"
    };
    private sealed class Factory(DbContextOptions<YTSDbContext> options) : IDbContextFactory<YTSDbContext>
    {
        public YTSDbContext CreateDbContext() => new(options);
    }

    private static ExternalTorrent Torrent(string quality = "1080p", string hash = "duplicate-hash") => new()
    {
        Url = "https://example.invalid/torrent", Hash = hash, Type = "fixture", Quality = quality
    };

    private static ExternalMovie Movie(int id, string? title = "Synthetic", int year = 2024, double rating = 8,
        List<string>? genres = null, List<ExternalTorrent>? torrents = null) => new()
    {
        Id = id, Url = "https://example.invalid/movie", Title = title, EnglishTitle = "English",
        LongTitle = "Long title", ImdbCode = "fixture-imdb", Year = year, Rating = rating, Runtime = 90,
        Genres = genres ?? ["Drama"], Language = "legacy-language", Torrents = torrents ?? [Torrent()]
    };

    private static ExternalMoviePage Page(int page, params ExternalMovie[] movies) => new(
        page, 20, movies.Length, $"page={page}", "{\"synthetic\":true}", movies);

    private static async Task<(SqliteConnection Connection, Factory Factory)> Database()
    {
        var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var factory = new Factory(new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options);
        await using var db = factory.CreateDbContext();
        await db.Database.EnsureCreatedAsync();
        return (connection, factory);
    }

    [Fact]
    public async Task PageCommitPreservesRepeatedIdsAndHashesAndAppliesOnlyExplicitCriteria()
    {
        var (connection, factory) = await Database();
        await using var keepOpen = connection;
        var sink = new SqliteCollectionPageSink(factory);
        var page = Page(1,
            Movie(11, torrents: [Torrent(), Torrent(), Torrent("720p")]),
            Movie(11), Movie(12, year: 1990), Movie(13, rating: 4),
            Movie(14, genres: ["Comedy"]), Movie(15, torrents: []),
            Movie(16, torrents: [Torrent("720p")]));
        var result = await sink.CommitAsync(page, Settings, Time, default);
        Assert.Equal(new PageCommitResult(2, 3), result);
        // Repeating a page creates new records, never an upsert or duplicate rejection.
        await sink.CommitAsync(Page(2, Movie(11)), Settings, Time, default);

        await using var db = factory.CreateDbContext();
        var movies = await db.MovieDetails.Include(m => m.Torrents).OrderBy(m => m.Id).ToListAsync();
        Assert.Equal(3, movies.Count);
        Assert.All(movies, movie =>
        {
            Assert.Equal(11, movie.MId);
            Assert.Equal("legacy-language", movie.Language);
            Assert.True(movie.IsActive);
            Assert.Equal(Time, movie.CreatedAt);
            Assert.All(movie.Torrents, torrent =>
            {
                Assert.Equal(movie.Id, torrent.MovieId);
                Assert.Equal("duplicate-hash", torrent.Hash);
                Assert.Equal("1080p", torrent.Quality);
                Assert.False(torrent.DeletedByMovie);
            });
        });
        Assert.Equal(3, movies.Select(m => m.Id).Distinct().Count());
        Assert.Equal(4, await db.TorrentDetails.CountAsync());
        var raw = await db.APIs.OrderBy(row => row.Id).ToListAsync();
        Assert.Equal(2, raw.Count);
        Assert.Equal(page.RawJson, raw[0].Response);
        Assert.Equal("page=2", raw[1].Payload);
    }

    [Fact]
    public async Task InvalidSelectedMetadataRejectsEntirePageWithoutTruncationOrRawRow()
    {
        var (connection, factory) = await Database();
        await using var keepOpen = connection;
        var sink = new SqliteCollectionPageSink(factory);
        await sink.CommitAsync(Page(1, Movie(11)), Settings, Time, default);
        var overlong = new string('x', 101);
        await Assert.ThrowsAsync<ApiException>(() => sink.CommitAsync(Page(2, Movie(12), Movie(13, overlong)), Settings, Time, default));

        await using var db = factory.CreateDbContext();
        Assert.Equal(11, (await db.MovieDetails.SingleAsync()).MId);
        Assert.Single(await db.TorrentDetails.ToListAsync());
        Assert.Single(await db.APIs.ToListAsync());
    }

    [Fact]
    public async Task DatabaseFailureRollsBackRawAndEveryMovieOnPageButNotEarlierPages()
    {
        var (connection, factory) = await Database();
        await using var keepOpen = connection;
        var sink = new SqliteCollectionPageSink(factory);
        await sink.CommitAsync(Page(1, Movie(11)), Settings, Time, default);
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER fail_collection BEFORE INSERT ON MOVIE_DETAILS
                WHEN NEW.MOVIE_ID = 13
                BEGIN SELECT RAISE(ABORT, 'fixture failure'); END;
                """);
        }
        await Assert.ThrowsAsync<DbUpdateException>(() => sink.CommitAsync(Page(2, Movie(12), Movie(13)), Settings, Time, default));
        await using var read = factory.CreateDbContext();
        Assert.Equal(11, (await read.MovieDetails.SingleAsync()).MId);
        Assert.Single(await read.TorrentDetails.ToListAsync());
        Assert.Single(await read.APIs.ToListAsync());
    }

    [Fact]
    public async Task EmptySelectedPageCommitsOnlyRawResponse_AndCancellationDoesNotWrite()
    {
        var (connection, factory) = await Database();
        await using var keepOpen = connection;
        var sink = new SqliteCollectionPageSink(factory);
        var result = await sink.CommitAsync(Page(1, Movie(11, torrents: [Torrent("720p")])), Settings, Time, default);
        Assert.Equal(new PageCommitResult(0, 0), result);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sink.CommitAsync(Page(2, Movie(12)), Settings, Time, cancellation.Token));
        await using var db = factory.CreateDbContext();
        Assert.Empty(await db.MovieDetails.ToListAsync());
        Assert.Empty(await db.TorrentDetails.ToListAsync());
        Assert.Single(await db.APIs.ToListAsync());
    }

    [Fact]
    public async Task NewOversizedStringsAreRejectedButUnchangedLegacyValuesRemainUntouched()
    {
        var (connection, factory) = await Database();
        await using var keepOpen = connection;
        await using var db = factory.CreateDbContext();
        var oversized = MovieFixture.Create(10, new string('x', 101));
        db.Add(oversized);
        await Assert.ThrowsAsync<ValidationException>(() => db.SaveChangesAsync());
        Assert.Equal(101, oversized.Title.Length);
        db.ChangeTracker.Clear();
        Assert.Empty(await db.MovieDetails.ToListAsync());
        var legacy = MovieFixture.Create(11, "Initial");
        db.Add(legacy);
        await db.SaveChangesAsync();
        var title = new string('l', 110);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE MOVIE_DETAILS SET MOVIE_TITLE = {title} WHERE ID = {legacy.Id}");
        db.ChangeTracker.Clear();
        var loaded = await db.MovieDetails.SingleAsync();
        loaded.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(title, (await db.MovieDetails.AsNoTracking().SingleAsync()).Title);
    }
}
