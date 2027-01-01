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
}

public sealed class LocalApiFixture : IDisposable
{
    private const string DbSetting = "ConnectionStrings__LocalDb";
    private const string LogSetting = "Serilog__FilePath";
    private readonly string? _previousConnection = Environment.GetEnvironmentVariable(DbSetting);
    private readonly string? _previousLog = Environment.GetEnvironmentVariable(LogSetting);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "YifyTests", Guid.NewGuid().ToString("N"));
    private TestApplication? _factory;

    public LocalApiFixture()
    {
        Directory.CreateDirectory(_directory);
        var dbPath = Path.Combine(_directory, "fixture.db");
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
            db.MovieDetails.AddRange(
                MovieFixture.Create(1, "Alpha", rating: 6),
                MovieFixture.Create(2, "Bravo", rating: 8),
                MovieFixture.Create(3, "Hidden", isActive: false, rating: 9));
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
