using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

[CollectionDefinition("Bulk metadata API", DisableParallelization = true)]
public class BulkMetadataCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Bulk metadata API")]
public class BulkMetadataApiTests(LocalApiFixture fixture)
{
    private const string Movies = "/api/v1/Data/Movies";
    private const string Torrents = "/api/v1/Data/Torrents";

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static async Task<long> FindMovie(HttpClient client, string title)
    {
        using var response = await client.GetAsync($"{Movies}/Filtered?scope=All&title={title}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(response);
        return Assert.Single(json.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64();
    }

    [Fact]
    public async Task MovieBulk_RejectsEntireBatchWhenOneRecordIsMissing()
    {
        using var client = fixture.CreateClient();
        var id = await FindMovie(client, "Alpha");
        using var response = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids = new[] { id, 999999L }, action = "Deactivate" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = await ReadAsync(response);
        var result = json.RootElement.GetProperty("data");
        Assert.False(result.GetProperty("committed").GetBoolean());
        Assert.Equal(0, result.GetProperty("changedCount").GetInt32());
        Assert.Equal(new[] { "NotApplied", "NotFound" },
            result.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("status").GetString()));
        using var unchanged = await client.GetAsync($"{Movies}/{id}");
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
    }

    [Fact]
    public async Task MovieBulk_DeleteAndRestoreCommitAllSelectedRecords()
    {
        using var client = fixture.CreateClient();
        var first = await FindMovie(client, "Alpha");
        var second = await FindMovie(client, "Bravo");
        var ids = new[] { first, second };

        using var delete = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids, action = "SoftDelete" });
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        using var deleteJson = await ReadAsync(delete);
        Assert.True(deleteJson.RootElement.GetProperty("data").GetProperty("committed").GetBoolean());
        Assert.Equal(2, deleteJson.RootElement.GetProperty("data").GetProperty("changedCount").GetInt32());

        using var repeated = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids, action = "SoftDelete" });
        using var repeatedJson = await ReadAsync(repeated);
        Assert.Equal(0, repeatedJson.RootElement.GetProperty("data").GetProperty("changedCount").GetInt32());

        using var restore = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids, action = "Restore" });
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        using var restoreJson = await ReadAsync(restore);
        Assert.Equal(2, restoreJson.RootElement.GetProperty("data").GetProperty("changedCount").GetInt32());
        foreach (var id in ids)
        {
            using var detail = await client.GetAsync($"{Movies}/{id}");
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        }
    }

    [Fact]
    public async Task TorrentBulk_ReturnsOrderedAppliedAndUnchangedOutcomes()
    {
        using var client = fixture.CreateClient();
        var movieId = await FindMovie(client, "Alpha");
        var ids = new List<long>();
        for (var i = 0; i < 2; i++)
        {
            using var create = await client.PostAsJsonAsync(Torrents, new TorrentCreateInput
            {
                MovieId = movieId, Hash = "bulk-fixture", Url = "https://example.invalid", Quality = "1080p", Type = "fixture"
            });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            using var json = await ReadAsync(create);
            ids.Add(json.RootElement.GetProperty("data").GetProperty("id").GetInt64());
        }

        using var deactivate = await client.PutAsJsonAsync($"{Torrents}/{ids[0]}/activation", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        using var activate = await client.PostAsJsonAsync($"{Torrents}/Bulk", new { ids, action = "Activate" });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        using var result = await ReadAsync(activate);
        var data = result.RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("changedCount").GetInt32());
        Assert.Equal(ids, data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt64()));
        Assert.Equal(new[] { "Applied", "Unchanged" },
            data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task BulkInput_RejectsEmptyDuplicateInvalidAndOversizedSelections()
    {
        using var client = fixture.CreateClient();
        foreach (var ids in new[] { Array.Empty<long>(), new[] { 1L, 1L }, new[] { 0L }, Enumerable.Range(1, 101).Select(i => (long)i).ToArray() })
        {
            using var response = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids, action = "Deactivate" });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        using var missingAction = await client.PostAsJsonAsync($"{Movies}/Bulk", new { ids = new[] { 1L } });
        Assert.Equal(HttpStatusCode.BadRequest, missingAction.StatusCode);
    }
}
