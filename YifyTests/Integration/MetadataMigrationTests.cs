using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using YifyCommon.Persistence;

namespace YifyTests.Integration;

public class MetadataMigrationTests
{
    private const string Initial = "20231102161733_Initial";
    private const string Lifecycle = "20270102000000_MetadataLifecycle";
    private const string Settings = "20270102010000_ApplicationSettings";
    private const string Latest = "20270102020000_CollectionExecution";

    private static DbContextOptions<YTSDbContext> Options(string path) =>
        new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(ConnectionString(path)).Options;

    private static string ConnectionString(string path) => new SqliteConnectionStringBuilder
    {
        DataSource = path,
        ForeignKeys = true,
        Pooling = false
    }.ToString();

    [Fact]
    public async Task FreshMigration_MatchesRuntimeModel()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using var db = new YTSDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
        await db.Database.MigrateAsync();

        Assert.Equal(new[] { Initial, Lifecycle, Settings, Latest }, await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.MovieDetails.ToListAsync());
        Assert.Empty(await db.TorrentDetails.ToListAsync());
        Assert.Empty(await db.ApplicationSettings.ToListAsync());
        Assert.Empty(await db.CollectionExecutions.ToListAsync());
    }

    [Fact]
    public async Task LegacyBackupCopy_UpgradesAndDowngradesWithoutLosingExistingRows()
    {
        var directory = Path.Combine(Path.GetTempPath(), "YifyMigrationTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var legacyPath = Path.Combine(directory, "legacy.sqlite");
        var copyPath = Path.Combine(directory, "upgrade-copy.sqlite");

        try
        {
            await using (var legacy = new YTSDbContext(Options(legacyPath)))
            {
                await legacy.GetService<IMigrator>().MigrateAsync(Initial);
                await SeedLegacyAsync(legacy);
            }

            // SQLite backup API captures a consistent database, not a file copy of an open DB.
            await using (var source = new SqliteConnection(ConnectionString(legacyPath)))
            await using (var target = new SqliteConnection(ConnectionString(copyPath)))
            {
                await source.OpenAsync();
                await target.OpenAsync();
                source.BackupDatabase(target);
            }

            await using (var upgraded = new YTSDbContext(Options(copyPath)))
            {
                await upgraded.Database.MigrateAsync();
                Assert.Equal(new[] { Initial, Lifecycle, Settings, Latest }, await upgraded.Database.GetAppliedMigrationsAsync());

                var movies = await upgraded.MovieDetails.AsNoTracking()
                    .Include(movie => movie.Torrents).OrderBy(movie => movie.Id).ToListAsync();

                Assert.Equal(new long[] { 101, 102 }, movies.Select(movie => movie.Id));
                Assert.All(movies, movie => Assert.Equal(123, movie.MId));
                Assert.All(movies, movie => Assert.Equal("legacy-imdb", movie.ImdbCode));
                Assert.Equal("Legacy one", movies[0].Title);
                Assert.Equal(new DateTime(2025, 1, 1, 12, 0, 0), movies[0].CreatedAt);
                Assert.False(movies[1].IsActive == true);
                Assert.NotNull(movies[1].DeletedAt);
                var torrents = movies.SelectMany(movie => movie.Torrents).OrderBy(torrent => torrent.Id).ToArray();
                Assert.Equal(new long[] { 201, 202 }, torrents.Select(torrent => torrent.Id));
                Assert.Equal(new long[] { 101, 102 }, torrents.Select(torrent => torrent.MovieId));
                Assert.All(torrents, torrent => Assert.Equal("legacy-hash", torrent.Hash));
                Assert.All(torrents, torrent => Assert.False(torrent.DeletedByMovie));
                Assert.Null(torrents[0].DeletedAt);
                Assert.NotNull(torrents[1].DeletedAt);
                Assert.Equal(1, await upgraded.APIs.CountAsync());
                Assert.Equal(1, await upgraded.InstanceLogs.CountAsync());
                Assert.Empty(await upgraded.ApplicationSettings.ToListAsync());
                Assert.Empty(await upgraded.CollectionExecutions.ToListAsync());

                await Assert.ThrowsAsync<SqliteException>(() =>
                    upgraded.Database.ExecuteSqlRawAsync("DELETE FROM MOVIE_DETAILS WHERE ID = 101"));

                await upgraded.GetService<IMigrator>().MigrateAsync(Initial);
                Assert.Equal(new[] { Initial }, await upgraded.Database.GetAppliedMigrationsAsync());
            }

            Assert.Equal(2L, await ScalarAsync(copyPath, "SELECT COUNT(*) FROM MOVIE_DETAILS"));
            Assert.Equal(2L, await ScalarAsync(copyPath, "SELECT COUNT(*) FROM TORRENT_DETAILS"));
            Assert.Equal(0L, await ScalarAsync(copyPath,
                "SELECT COUNT(*) FROM pragma_table_info('TORRENT_DETAILS') WHERE name = 'DELETED_BY_MOVIE'"));

            await using (var reupgraded = new YTSDbContext(Options(copyPath)))
            {
                await reupgraded.Database.MigrateAsync();
                Assert.Equal(2, await reupgraded.TorrentDetails.CountAsync());
                Assert.Empty(await reupgraded.ApplicationSettings.ToListAsync());
                Assert.Empty(await reupgraded.CollectionExecutions.ToListAsync());
            }

            // The source copy is still exactly at the legacy schema and row counts.
            Assert.Equal(0L, await ScalarAsync(legacyPath,
                "SELECT COUNT(*) FROM pragma_table_info('TORRENT_DETAILS') WHERE name = 'DELETED_BY_MOVIE'"));
            Assert.Equal(2L, await ScalarAsync(legacyPath, "SELECT COUNT(*) FROM MOVIE_DETAILS"));
            Assert.Equal(2L, await ScalarAsync(legacyPath, "SELECT COUNT(*) FROM TORRENT_DETAILS"));
            Assert.Equal(1L, await ScalarAsync(legacyPath, "SELECT COUNT(*) FROM __EFMigrationsHistory"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<long> ScalarAsync(string path, string sql)
    {
        await using var connection = new SqliteConnection(ConnectionString(path));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task SeedLegacyAsync(YTSDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO MOVIE_DETAILS
              (ID, MOVIE_ID, MOVIE_URL, MOVIE_TITLE, MOVIE_ENGLISH_TITLE, MOVIE_LONG_TITLE,
              IMDB_CODE, RELEASE_YEAR, RATING, MOVIE_LENGTH, GENRES, MOVIE_LANGUAGE,
              IS_ACTIVE, DELETED_AT, CREATED_AT, UPDATED_AT)
            VALUES
              (101,123,'https://example.invalid/1','Legacy one','Legacy one','Legacy one','legacy-imdb',
              2024,8.0,100,'Drama','en',1,NULL,'2025-01-01 12:00:00','2025-01-01 12:00:00'),
              (102,123,'https://example.invalid/2','Legacy duplicate','Legacy duplicate','Legacy duplicate','legacy-imdb',
              2024,8.0,100,'Drama','en',0,'2025-02-01 00:00:00','2025-01-01 12:00:00','2025-02-01 00:00:00');

            INSERT INTO TORRENT_DETAILS
              (ID, TORRENT_URL, TORRENT_HASH, TORRENT_QUALITY, TORRENT_TYPE, MOVIE_ID,
              IS_ACTIVE, DELETED_AT, CREATED_AT, UPDATED_AT)
            VALUES
              (201,'https://example.invalid/t1','legacy-hash','1080p','fixture',101,1,NULL,
              '2025-01-01 12:00:00','2025-01-01 12:00:00'),
              (202,'https://example.invalid/t2','legacy-hash','1080p','fixture',102,0,'2025-02-01 00:00:00',
              '2025-01-01 12:00:00','2025-02-01 00:00:00');

            INSERT INTO API (ID, API_NAME, API_ENDPOINT, API_PAYLOAD, API_RESPONSE, IS_ACTIVE, CREATED_AT, UPDATED_AT)
              VALUES (301,'Movies','https://example.invalid','page=1',{0},1,'2025-01-01 12:00:00','2025-01-01 12:00:00');
            INSERT INTO INSTANCE_LOGS (ID, RAN_SUCCESSFULLY, IS_ACTIVE, CREATED_AT, UPDATED_AT)
              VALUES (401,1,1,'2025-01-01 12:00:00','2025-01-01 12:00:00');
            """, "{}");
    }
}
