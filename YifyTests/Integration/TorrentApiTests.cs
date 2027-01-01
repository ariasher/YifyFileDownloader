using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

[CollectionDefinition("Torrent API", DisableParallelization = true)]
public class TorrentApiCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Torrent API")]
public class TorrentApiTests(LocalApiFixture fixture)
{
    private const string Route = "/api/v1/Data/Torrents";

    private static TorrentCreateInput Input(long movieId, string hash) => new()
    {
        MovieId = movieId, Url = "https://example.invalid/torrent", Hash = hash, Quality = "1080p", Type = "fixture"
    };

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static async Task<long> FindMovieId(HttpClient client, string title)
    {
        using var response = await client.GetAsync("/api/v1/Data/Movies/Filtered?scope=All&title=" + title);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(response);
        return Assert.Single(json.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64();
    }

    private static async Task<long> CreateTorrent(HttpClient client, long movieId, string hash)
    {
        using var response = await client.PostAsJsonAsync(Route, Input(movieId, hash));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        using var json = await ReadAsync(response);
        return json.RootElement.GetProperty("data").GetProperty("id").GetInt64();
    }

    [Fact]
    public async Task CreateAndList_AllowDuplicateHashesAndReturnStablePagination()
    {
        using var client = fixture.CreateClient();
        var movieId = await FindMovieId(client, "Alpha");
        var first = await CreateTorrent(client, movieId, "duplicate-review-fixture");
        var second = await CreateTorrent(client, movieId, "duplicate-review-fixture");
        Assert.NotEqual(first, second);

        using var response = await client.GetAsync($"{Route}?movieId={movieId}&hash=DUPLICATE-REVIEW-FIXTURE&quality=1080P&limit=1&page=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(response);
        var item = Assert.Single(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(first, item.GetProperty("id").GetInt64());
        Assert.Equal(movieId, item.GetProperty("movieId").GetInt64());
        Assert.Equal(2, json.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());

        using var next = await client.GetAsync($"{Route}?movieId={movieId}&hash=duplicate-review-fixture&limit=1&page=2");
        using var nextJson = await ReadAsync(next);
        Assert.Equal(second, Assert.Single(nextJson.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64());
    }

    [Fact]
    public async Task IndependentLifecycleAndUpdate_PreserveParentAndActivation()
    {
        using var client = fixture.CreateClient();
        var movieId = await FindMovieId(client, "Alpha");
        var id = await CreateTorrent(client, movieId, "independent-lifecycle-fixture");
        using var before = await client.GetAsync($"{Route}/{id}");
        using var beforeJson = await ReadAsync(before);
        var createdAt = beforeJson.RootElement.GetProperty("data").GetProperty("createdAt").GetString();

        using var deactivate = await client.PutAsJsonAsync($"{Route}/{id}/activation", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        using var edit = await client.PutAsJsonAsync($"{Route}/{id}", new
        {
            url = "https://example.invalid/edited", hash = "independent-edited", quality = "720p", type = "fixture", movieId = 999999
        });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        using var editJson = await ReadAsync(edit);
        var edited = editJson.RootElement.GetProperty("data");
        Assert.Equal(movieId, edited.GetProperty("movieId").GetInt64());
        Assert.Equal(createdAt, edited.GetProperty("createdAt").GetString());
        Assert.False(edited.GetProperty("isActive").GetBoolean());

        using var delete = await client.DeleteAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        using var deleted = await client.GetAsync($"{Route}/{id}?scope=Deleted");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using var deletedJson = await ReadAsync(deleted);
        Assert.False(deletedJson.RootElement.GetProperty("data").GetProperty("deletedByMovie").GetBoolean());

        using var activateWhileDeleted = await client.PutAsJsonAsync($"{Route}/{id}/activation", new { isActive = true });
        Assert.Equal(HttpStatusCode.Conflict, activateWhileDeleted.StatusCode);
        using var restore = await client.PostAsync($"{Route}/{id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        using var restoreJson = await ReadAsync(restore);
        Assert.False(restoreJson.RootElement.GetProperty("data").GetProperty("isActive").GetBoolean());
        Assert.Equal(JsonValueKind.Null, restoreJson.RootElement.GetProperty("data").GetProperty("deletedAt").ValueKind);
        using var activate = await client.PutAsJsonAsync($"{Route}/{id}/activation", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        using var visible = await client.GetAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
    }

    [Fact]
    public async Task DeletedParent_BlocksMutationsAndRestoresCascadeChildren()
    {
        using var client = fixture.CreateClient();
        var movieId = await FindMovieId(client, "Bravo");
        var id = await CreateTorrent(client, movieId, "parent-cascade-fixture");

        using var parentDelete = await client.DeleteAsync($"/api/v1/Data/Movies/{movieId}");
        Assert.Equal(HttpStatusCode.OK, parentDelete.StatusCode);
        using var visible = await client.GetAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, visible.StatusCode);
        using var restore = await client.PostAsync($"{Route}/{id}/restore", null);
        Assert.Equal(HttpStatusCode.Conflict, restore.StatusCode);
        using var create = await client.PostAsJsonAsync(Route, Input(movieId, "parent-deleted-fixture"));
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        using var admin = await client.GetAsync($"{Route}/{id}?scope=Deleted");
        using var adminJson = await ReadAsync(admin);
        Assert.True(adminJson.RootElement.GetProperty("data").GetProperty("deletedByMovie").GetBoolean());

        using var parentRestore = await client.PostAsync($"/api/v1/Data/Movies/{movieId}/restore", null);
        Assert.Equal(HttpStatusCode.OK, parentRestore.StatusCode);
        using var restored = await client.GetAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        using var restoredJson = await ReadAsync(restored);
        Assert.False(restoredJson.RootElement.GetProperty("data").GetProperty("deletedByMovie").GetBoolean());
    }

    [Fact]
    public async Task InactiveParent_HidesNormalTorrentReadsWithoutChangingChildState()
    {
        using var client = fixture.CreateClient();
        var movieId = await FindMovieId(client, "Hidden");
        var id = await CreateTorrent(client, movieId, "inactive-parent-fixture");
        using var active = await client.GetAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, active.StatusCode);
        using var all = await client.GetAsync($"{Route}/{id}?scope=All");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        using var allJson = await ReadAsync(all);
        Assert.True(allJson.RootElement.GetProperty("data").GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task InvalidOrMissingMetadata_Returns400Or404()
    {
        using var client = fixture.CreateClient();
        using var missing = await client.PostAsJsonAsync(Route, Input(999999, "missing-parent"));
        using var invalid = await client.PostAsJsonAsync(Route, new { movieId = 0, url = "invalid", hash = "" });
        using var missingDetail = await client.GetAsync($"{Route}/999999");
        using var invalidFilter = await client.GetAsync($"{Route}?movieId=0");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDetail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidFilter.StatusCode);
    }
}
