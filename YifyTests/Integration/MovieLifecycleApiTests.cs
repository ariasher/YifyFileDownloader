using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace YifyTests.Integration;

[CollectionDefinition("Movie lifecycle API", DisableParallelization = true)]
public class MovieLifecycleCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Movie lifecycle API")]
public class MovieLifecycleApiTests(LocalApiFixture fixture)
{
    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static async Task<long> FindId(HttpClient client, string title)
    {
        using var response = await client.GetAsync("/api/v1/Data/Movies/Filtered?scope=All&title=" + title);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(response);
        return Assert.Single(json.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64();
    }

    [Fact]
    public async Task DeleteAndRestore_CascadeOnlyPreviouslyUndeletedTorrentsAndPreserveActivation()
    {
        using var client = fixture.CreateClient();
        var id = await FindId(client, "Alpha");
        var detailRoute = $"/api/v1/Data/Movies/{id}?scope=All";

        using var before = await client.GetAsync(detailRoute);
        using var beforeJson = await ReadAsync(before);
        var original = beforeJson.RootElement.GetProperty("data").GetProperty("torrents").EnumerateArray().ToArray();
        Assert.Equal(3, original.Length);
        var independentlyDeleted = Assert.Single(original.Where(torrent => torrent.GetProperty("deletedAt").ValueKind != JsonValueKind.Null));
        var independentId = independentlyDeleted.GetProperty("id").GetInt64();
        var independentTime = independentlyDeleted.GetProperty("deletedAt").GetString();
        var originalStates = original.ToDictionary(torrent => torrent.GetProperty("id").GetInt64(), torrent => torrent.GetProperty("isActive").GetBoolean());

        using var deleted = await client.DeleteAsync($"/api/v1/Data/Movies/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using var activeDetail = await client.GetAsync($"/api/v1/Data/Movies/{id}");
        Assert.Equal(HttpStatusCode.NotFound, activeDetail.StatusCode);

        using var afterDelete = await client.GetAsync(detailRoute);
        using var afterDeleteJson = await ReadAsync(afterDelete);
        var deletedMovie = afterDeleteJson.RootElement.GetProperty("data");
        var movieDeletion = deletedMovie.GetProperty("deletedAt").GetString();
        Assert.NotNull(movieDeletion);
        Assert.True(deletedMovie.GetProperty("isActive").GetBoolean());
        var children = deletedMovie.GetProperty("torrents").EnumerateArray().ToArray();
        Assert.Equal(3, children.Length);
        foreach (var torrent in children)
        {
            var torrentId = torrent.GetProperty("id").GetInt64();
            Assert.Equal(originalStates[torrentId], torrent.GetProperty("isActive").GetBoolean());
            Assert.Equal(torrentId != independentId, torrent.GetProperty("deletedByMovie").GetBoolean());
            Assert.Equal(torrentId == independentId ? independentTime : movieDeletion, torrent.GetProperty("deletedAt").GetString());
        }

        using var conflict = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}/activation", new { isActive = false });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var repeatedDelete = await client.DeleteAsync($"/api/v1/Data/Movies/{id}");
        using var repeatedJson = await ReadAsync(repeatedDelete);
        Assert.Equal("Movie state unchanged.", repeatedJson.RootElement.GetProperty("message").GetString());

        using var restore = await client.PostAsync($"/api/v1/Data/Movies/{id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        using var restored = await client.GetAsync(detailRoute);
        using var restoredJson = await ReadAsync(restored);
        var restoredMovie = restoredJson.RootElement.GetProperty("data");
        Assert.Equal(JsonValueKind.Null, restoredMovie.GetProperty("deletedAt").ValueKind);
        foreach (var torrent in restoredMovie.GetProperty("torrents").EnumerateArray())
        {
            var torrentId = torrent.GetProperty("id").GetInt64();
            Assert.False(torrent.GetProperty("deletedByMovie").GetBoolean());
            Assert.Equal(originalStates[torrentId], torrent.GetProperty("isActive").GetBoolean());
            Assert.Equal(torrentId == independentId ? independentTime : null, torrent.GetProperty("deletedAt").GetString());
        }
        using var repeatedRestore = await client.PostAsync($"/api/v1/Data/Movies/{id}/restore", null);
        using var repeatedRestoreJson = await ReadAsync(repeatedRestore);
        Assert.Equal("Movie state unchanged.", repeatedRestoreJson.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Activation_IsIndependentAndIdempotent()
    {
        using var client = fixture.CreateClient();
        var id = await FindId(client, "Bravo");
        using var deactivate = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}/activation", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        using var missing = await client.GetAsync($"/api/v1/Data/Movies/{id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var inactive = await client.GetAsync($"/api/v1/Data/Movies/{id}?scope=Inactive");
        using var inactiveJson = await ReadAsync(inactive);
        Assert.False(inactiveJson.RootElement.GetProperty("data").GetProperty("isActive").GetBoolean());
        Assert.Equal(JsonValueKind.Null, inactiveJson.RootElement.GetProperty("data").GetProperty("deletedAt").ValueKind);

        using var activate = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}/activation", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        using var repeated = await client.PutAsJsonAsync($"/api/v1/Data/Movies/{id}/activation", new { isActive = true });
        using var repeatJson = await ReadAsync(repeated);
        Assert.Equal("Movie state unchanged.", repeatJson.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task InvalidOrMissingLifecycleRequests_Return400Or404()
    {
        using var client = fixture.CreateClient();
        using var missing = await client.DeleteAsync("/api/v1/Data/Movies/999999");
        using var invalid = await client.PostAsync("/api/v1/Data/Movies/0/restore", null);
        using var empty = await client.PutAsJsonAsync("/api/v1/Data/Movies/999999/activation", new Dictionary<string, bool>());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }
}
