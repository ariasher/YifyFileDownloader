using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

// Separate fixture from the read-only smoke collection. Mutations cannot change its expected counts.
[CollectionDefinition("Movie write API", DisableParallelization = true)]
public class MovieWriteCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Movie write API")]
public class MovieWriteApiTests(LocalApiFixture fixture)
{
    private static MovieMetadataInput Input(string title, int movieId = 9000) => new()
    {
        MovieId = movieId, Url = "https://example.invalid/movie", Title = title,
        EnglishTitle = title, LongTitle = title, ImdbCode = "fixture-write",
        Year = 2024, Rating = 8.5, Runtime = 100, Genres = "drama, Sci-Fi", Language = "EN"
    };

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    [Fact]
    public async Task Create_ReturnsLocationAndAllowsDuplicateBusinessIdentifiers()
    {
        using var client = fixture.CreateClient();
        using var first = await client.PostAsJsonAsync("/api/v1/Data/Movies", Input("Created first"));
        using var second = await client.PostAsJsonAsync("/api/v1/Data/Movies", Input("Created second"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.NotNull(first.Headers.Location);
        using var firstJson = await ReadAsync(first);
        using var secondJson = await ReadAsync(second);
        var one = firstJson.RootElement.GetProperty("data");
        var two = secondJson.RootElement.GetProperty("data");
        Assert.NotEqual(one.GetProperty("id").GetInt64(), two.GetProperty("id").GetInt64());
        Assert.Equal(9000, one.GetProperty("movieId").GetInt32());
        Assert.Equal(9000, two.GetProperty("movieId").GetInt32());
        Assert.True(one.GetProperty("isActive").GetBoolean());
        Assert.Equal("Drama,Sci-Fi", one.GetProperty("genres").GetString());
        Assert.Equal("en", one.GetProperty("language").GetString());
        Assert.Null(one.GetProperty("deletedAt").GetString());
        using var detail = await client.GetAsync(first.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var detailJson = await ReadAsync(detail);
        Assert.Equal(one.GetProperty("id").GetInt64(), detailJson.RootElement.GetProperty("data").GetProperty("id").GetInt64());
    }

    [Fact]
    public async Task Update_PreservesInternalIdCreatedDateAndInactiveState()
    {
        using var client = fixture.CreateClient();
        using var list = await client.GetAsync("/api/v1/Data/Movies?scope=Inactive");
        using var listJson = await ReadAsync(list);
        var original = Assert.Single(listJson.RootElement.GetProperty("data").EnumerateArray());
        var id = original.GetProperty("id").GetInt64();

        using var update = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}", Input("Edited inactive", 9001));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var result = await ReadAsync(update);
        var movie = result.RootElement.GetProperty("data");
        Assert.Equal(id, movie.GetProperty("id").GetInt64());
        Assert.Equal(original.GetProperty("createdAt").GetString(), movie.GetProperty("createdAt").GetString());
        Assert.False(movie.GetProperty("isActive").GetBoolean());
        Assert.Equal(9001, movie.GetProperty("movieId").GetInt32());
        Assert.Equal("Edited inactive", movie.GetProperty("title").GetString());

        using var persisted = await client.GetAsync($"/api/v1/Data/Movies/{id}?scope=Inactive");
        Assert.Equal(HttpStatusCode.OK, persisted.StatusCode);
        using var persistedJson = await ReadAsync(persisted);
        Assert.Equal("Edited inactive", persistedJson.RootElement.GetProperty("data").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Update_DoesNotModifyExistingTorrentRelationships()
    {
        using var client = fixture.CreateClient();
        using var list = await client.GetAsync("/api/v1/Data/Movies/Filtered?title=Alpha");
        using var listJson = await ReadAsync(list);
        var id = Assert.Single(listJson.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64();

        using var update = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}", Input("Updated Alpha", 101));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var detail = await client.GetAsync($"/api/v1/Data/Movies/{id}?scope=All");
        using var json = await ReadAsync(detail);
        Assert.Equal(3, json.RootElement.GetProperty("data").GetProperty("torrents").GetArrayLength());
    }

    [Fact]
    public async Task Update_MissingOrDeletedMovie_Returns404Or409()
    {
        using var client = fixture.CreateClient();
        using var list = await client.GetAsync("/api/v1/Data/Movies?scope=Deleted");
        using var listJson = await ReadAsync(list);
        var id = Assert.Single(listJson.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64();
        using var deleted = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}", Input("Forbidden edit"));
        using var missing = await client.PutAsJsonAsync("/api/v1/Data/Movies/999999", Input("Missing"));
        Assert.Equal(HttpStatusCode.Conflict, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task InvalidInput_Returns400WithoutPersistingRecord()
    {
        using var client = fixture.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/Data/Movies", new
        {
            movieId = 9999, title = new string('x', 101), url = "invalid", rating = 15,
            language = "All", year = 2024
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var result = await ReadAsync(response);
        Assert.Equal("Error", result.RootElement.GetProperty("status").GetString());
        Assert.NotEmpty(result.RootElement.GetProperty("data").EnumerateArray());
        using var list = await client.GetAsync("/api/v1/Data/Movies/Filtered?title=" + new string('x', 101));
        using var json = await ReadAsync(list);
        Assert.Empty(json.RootElement.GetProperty("data").EnumerateArray());
    }
}
