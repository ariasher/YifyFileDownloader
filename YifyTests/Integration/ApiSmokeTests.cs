using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using YifyCommon.Persistence;
using YifyTests.Fixtures;

namespace YifyTests.Integration;

// The API reads its logging configuration during startup. Isolate process-level
// overrides, and do not let this collection run concurrently with other tests.
[CollectionDefinition("API smoke", DisableParallelization = true)]
public class ApiSmokeCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("API smoke")]
public class ApiSmokeTests(LocalApiFixture fixture)
{
    [Fact]
    public async Task VersionedEndpoint_RespondsWithoutExternalRequests()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/v1/Data/Get");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Hey", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MovieList_ReturnsOnlyActiveFixtureMovies()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/v1/Data/Movies?limit=10&page=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var titles = json.RootElement.GetProperty("data").EnumerateArray()
            .Select(x => x.GetProperty("title").GetString()).ToArray();

        Assert.Equal(new[] { "Alpha", "Bravo" }, titles);
    }

    [Fact]
    public async Task FilteredList_FiltersByRating()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/v1/Data/Movies/Filtered?limit=10&page=1&minRating=7&maxRating=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var movie = Assert.Single(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("Bravo", movie.GetProperty("title").GetString());
    }

    [Fact]
    public async Task MovieList_InvalidPageReturnsBadRequest()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/v1/Data/Movies?limit=10&page=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
    [Fact]
    public async Task MovieList_OmittedPaginationUsesDefaults()
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync("/api/v1/Data/Movies");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetProperty("data").GetArrayLength());
    }

    [Theory]
    [InlineData("/api/v1/Data/Movies?limit=not-a-number")]
    [InlineData("/api/v1/Data/Movies/Filtered?languages=not-a-language-code")]
    [InlineData("/api/v1/Data/Movies/Filtered?minRating=11")]
    public async Task InvalidRequests_UseConsistentErrorEnvelope(string route)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Error", json.RootElement.GetProperty("status").GetString());
        Assert.NotEmpty(json.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task MoviePagination_ReturnsStablePagesAndTotalCount()
    {
        using var client = fixture.CreateClient();
        using var first = await client.GetAsync("/api/v1/Data/Movies/Filtered?limit=1&page=1&sortingFilter.fields=Year");
        using var second = await client.GetAsync("/api/v1/Data/Movies/Filtered?limit=1&page=2&sortingFilter.fields=Year");
        using var beyond = await client.GetAsync("/api/v1/Data/Movies?limit=100&page=2147483647");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, beyond.StatusCode);

        using var one = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        using var two = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        using var empty = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync());
        Assert.Equal("Alpha", Assert.Single(one.RootElement.GetProperty("data").EnumerateArray()).GetProperty("title").GetString());
        Assert.Equal("Bravo", Assert.Single(two.RootElement.GetProperty("data").EnumerateArray()).GetProperty("title").GetString());
        var pagination = one.RootElement.GetProperty("pagination");
        Assert.Equal(2, pagination.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, pagination.GetProperty("totalPages").GetInt64());
        Assert.Equal(1, pagination.GetProperty("limit").GetInt32());
        Assert.Equal(2, empty.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());
        Assert.Empty(empty.RootElement.GetProperty("data").EnumerateArray());
    }

    [Theory]
    [InlineData("scope=Inactive", "Hidden")]
    [InlineData("scope=Deleted", "Deleted")]
    public async Task MovieScope_SeparatesInactiveAndDeleted(string query, string title)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync("/api/v1/Data/Movies?" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(title, Assert.Single(json.RootElement.GetProperty("data").EnumerateArray()).GetProperty("title").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());
    }

    [Theory]
    [InlineData("genres=Drama")]
    [InlineData("genres=Sci-Fi")]
    [InlineData("languages=en")]
    [InlineData("title=alp")]
    public async Task MovieFilters_MatchCompleteTokensAndTitle(string query)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync("/api/v1/Data/Movies/Filtered?" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var movie = Assert.Single(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("Alpha", movie.GetProperty("title").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task MovieDetail_UsesInternalIdAndReturnsOnlyVisibleTorrentsByDefault()
    {
        using var client = fixture.CreateClient();
        using var list = await client.GetAsync("/api/v1/Data/Movies?limit=1");
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var first = Assert.Single(listJson.RootElement.GetProperty("data").EnumerateArray());
        long id = first.GetProperty("id").GetInt64();

        using var detail = await client.GetAsync($"/api/v1/Data/Movies/{id}");
        using var all = await client.GetAsync($"/api/v1/Data/Movies/{id}?scope=All");
        using var missing = await client.GetAsync("/api/v1/Data/Movies/999999");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var json = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        using var allJson = JsonDocument.Parse(await all.Content.ReadAsStringAsync());
        var movie = json.RootElement.GetProperty("data");
        Assert.Equal(id, movie.GetProperty("id").GetInt64());
        Assert.Equal(101, movie.GetProperty("movieId").GetInt32());
        var visible = Assert.Single(movie.GetProperty("torrents").EnumerateArray());
        Assert.Equal(id, visible.GetProperty("movieId").GetInt64());
        Assert.Equal(3, allJson.RootElement.GetProperty("data").GetProperty("torrents").GetArrayLength());
    }

}

public sealed class LocalApiFixture : IDisposable
{
    private const string DbSetting = "ConnectionStrings__LocalDb";
    private const string LogSetting = "Serilog__FilePath";
    private readonly string? _previousPath = Environment.GetEnvironmentVariable(DatabaseBootstrap.DatabasePathVariable);
    private readonly string? _previousConnection = Environment.GetEnvironmentVariable(DbSetting);
    private readonly string? _previousLog = Environment.GetEnvironmentVariable(LogSetting);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "YifyTests", Guid.NewGuid().ToString("N"));
    private TestApplication? _factory;

    public LocalApiFixture()
    {
        Directory.CreateDirectory(_directory);
        var dbPath = Path.Combine(_directory, "fixture.db");
        // Runtime bootstrap will not create files; this isolated fixture owns its empty file.
        using (File.Create(dbPath)) { }
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        try
        {
            // These environment variables are read by the real startup configuration
            // before the host is built, including the existing file logger.
            Environment.SetEnvironmentVariable(DatabaseBootstrap.DatabasePathVariable, null);
            Environment.SetEnvironmentVariable(DbSetting, connection);
            Environment.SetEnvironmentVariable(LogSetting, Path.Combine(_directory, "test.log"));
            _factory = new TestApplication();

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<YTSDbContext>();
            // Fail closed before schema creation if configuration isolation failed.
            var effective = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
            if (effective.DataSource != dbPath)
                throw new InvalidOperationException("API test database isolation was not applied.");

            db.Database.EnsureCreated();
            var alpha = MovieFixture.Create(101, "Alpha", rating: 6);
            alpha.Genres = "Drama, Sci-Fi";
            alpha.Language = "en";
            MovieFixture.AttachTorrent(alpha);
            MovieFixture.AttachTorrent(alpha).IsActive = false;
            MovieFixture.AttachTorrent(alpha).DeletedAt = DateTime.UtcNow;
            var bravo = MovieFixture.Create(102, "Bravo", rating: 8);
            bravo.Genres = "Dramatic,Crime"; // Synthetic legacy token; must not match Drama.
            bravo.Language = "eng"; // Synthetic legacy language; must not match en.
            var deleted = MovieFixture.Create(104, "Deleted");
            deleted.DeletedAt = DateTime.UtcNow;
            db.MovieDetails.AddRange(alpha, bravo, MovieFixture.Create(103, "Hidden", isActive: false, rating: 9), deleted);
            db.SaveChanges();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public HttpClient CreateClient() => _factory!.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public void Dispose()
    {
        try
        {
            _factory?.Dispose();
            Serilog.Log.CloseAndFlush();
        }
        finally
        {
            Environment.SetEnvironmentVariable(DatabaseBootstrap.DatabasePathVariable, _previousPath);
            Environment.SetEnvironmentVariable(DbSetting, _previousConnection);
            Environment.SetEnvironmentVariable(LogSetting, _previousLog);
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class TestApplication : WebApplicationFactory<global::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
            => builder.UseEnvironment("Testing");
    }
}
