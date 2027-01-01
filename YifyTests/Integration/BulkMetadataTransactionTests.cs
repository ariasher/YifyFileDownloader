using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Services;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

public class BulkMetadataTransactionTests
{
    [Fact]
    public async Task PersistenceFailure_RollsBackEverySelectedMovie()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<YTSDbContext>().UseSqlite(connection).Options;
        await using var db = new YTSDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var first = MovieFixture.Create(100, "First");
        var second = MovieFixture.Create(101, "Second");
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Trigger intentionally rejects the second row only. This is a synthetic database.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER fixture_reject_second BEFORE UPDATE ON MOVIE_DETAILS
            WHEN OLD.MOVIE_ID = 101 AND NEW.IS_ACTIVE = 0
            BEGIN SELECT RAISE(ABORT, 'Fixture bulk failure'); END;
            """);

        var service = new BulkMetadataService(db);
        await Assert.ThrowsAsync<DbUpdateException>(() => service.ChangeMoviesAsync(new BulkLifecycleRequest
        {
            Ids = [first.Id, second.Id], Action = MetadataLifecycleAction.Deactivate
        }));

        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(2, await db.MovieDetails.CountAsync(movie => movie.IsActive == true));
    }
}
