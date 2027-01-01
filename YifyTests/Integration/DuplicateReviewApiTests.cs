using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

[CollectionDefinition("Duplicate review API", DisableParallelization = true)]
public class DuplicateReviewCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Duplicate review API")]
public class DuplicateReviewApiTests(LocalApiFixture fixture)
{
    private const string Movies = "/api/v1/Data/Movies";
    private const string Torrents = "/api/v1/Data/Torrents";

    private static async Task<JsonDocument> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static async Task<long> CreateMovie(HttpClient client, int id, string title, string imdb)
    {
        using var response = await client.PostAsJsonAsync(Movies, new MovieMetadataInput
        {
            MovieId = id, Title = title, EnglishTitle = title, LongTitle = title, ImdbCode = imdb,
            Url = "https://example.invalid/movie", Year = 2024, Rating = 8, Runtime = 100, Language = "en", Genres = "Drama"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").GetProperty("id").GetInt64();
    }

    [Fact]
    public async Task MovieCandidates_SeparateExternalIdAndImdbRules_ManualDeleteRemovesCandidate()
    {
        using var client = fixture.CreateClient();
        var first = await CreateMovie(client, 9901, "Duplicate one", "fixture-shared");
        var second = await CreateMovie(client, 9901, "Duplicate two", "fixture-other");
        var third = await CreateMovie(client, 9902, "Duplicate three", "FIXTURE-SHARED");
        using var inactive = await client.PutAsJsonAsync($"{Movies}/{second}/activation", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, inactive.StatusCode);

        using var externalResponse = await client.GetAsync($"{Movies}/Duplicates?kind=ExternalId&limit=1");
        using var external = await Read(externalResponse);
        var group = Assert.Single(external.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("9901", group.GetProperty("key").GetString());
        Assert.Equal(2, group.GetProperty("count").GetInt64());

        using var firstPage = await client.GetAsync($"{Movies}/Duplicates/Members?kind=ExternalId&key=9901&limit=1");
        using var members = await Read(firstPage);
        Assert.Equal(first, Assert.Single(members.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64());
        Assert.Equal(2, members.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());
        using var secondPage = await client.GetAsync($"{Movies}/Duplicates/Members?kind=ExternalId&key=9901&limit=1&page=2");
        using var memberTwo = await Read(secondPage);
        Assert.Equal(second, Assert.Single(memberTwo.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetInt64());

        using var imdbResult = await client.GetAsync($"{Movies}/Duplicates?kind=ImdbCode");
        using var imdb = await Read(imdbResult);
        Assert.Equal("FIXTURE-SHARED", Assert.Single(imdb.RootElement.GetProperty("data").EnumerateArray()).GetProperty("key").GetString());
        using var imdbMembers = await client.GetAsync($"{Movies}/Duplicates/Members?kind=ImdbCode&key=fixture-shared");
        using var imdbRows = await Read(imdbMembers);
        Assert.Equal(new[] { first, third }, imdbRows.RootElement.GetProperty("data").EnumerateArray().Select(row => row.GetProperty("id").GetInt64()));

        // Existing lifecycle endpoint only; duplicate discovery itself never deletes anything.
        using var delete = await client.DeleteAsync($"{Movies}/{second}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        using var normalResponse = await client.GetAsync($"{Movies}/Duplicates?kind=ExternalId");
        using var normal = await Read(normalResponse);
        Assert.Empty(normal.RootElement.GetProperty("data").EnumerateArray());
        using var auditResponse = await client.GetAsync($"{Movies}/Duplicates?kind=ExternalId&includeDeleted=true");
        using var audit = await Read(auditResponse);
        Assert.Equal(2, Assert.Single(audit.RootElement.GetProperty("data").EnumerateArray()).GetProperty("count").GetInt64());
    }

    [Fact]
    public async Task TorrentCandidates_IncludeInactiveAndAuditDeleted_AndCanBePaged()
    {
        using var client = fixture.CreateClient();
        using var groupsResponse = await client.GetAsync($"{Torrents}/Duplicates");
        using var groups = await Read(groupsResponse);
        var group = Assert.Single(groups.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("FIXTURE-HASH", group.GetProperty("key").GetString());
        Assert.Equal(2, group.GetProperty("count").GetInt64());
        using var auditResponse = await client.GetAsync($"{Torrents}/Duplicates?includeDeleted=true");
        using var audit = await Read(auditResponse);
        Assert.Equal(3, Assert.Single(audit.RootElement.GetProperty("data").EnumerateArray()).GetProperty("count").GetInt64());
        using var membersResponse = await client.GetAsync($"{Torrents}/Duplicates/Members?key=fixture-hash&limit=1&page=2");
        using var members = await Read(membersResponse);
        var row = Assert.Single(members.RootElement.GetProperty("data").EnumerateArray());
        Assert.False(row.GetProperty("isActive").GetBoolean());
        Assert.Equal(2, members.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt64());
        using var deletedPageResponse = await client.GetAsync($"{Torrents}/Duplicates/Members?key=fixture-hash&includeDeleted=true&limit=1&page=3");
        using var deletedPage = await Read(deletedPageResponse);
        Assert.NotEqual(JsonValueKind.Null, Assert.Single(deletedPage.RootElement.GetProperty("data").EnumerateArray()).GetProperty("deletedAt").ValueKind);
    }

    [Theory]
    [InlineData("/api/v1/Data/Movies/Duplicates?kind=99")]
    [InlineData("/api/v1/Data/Torrents/Duplicates?limit=101")]
    [InlineData("/api/v1/Data/Movies/Duplicates/Members?kind=ExternalId&key=invalid")]
    [InlineData("/api/v1/Data/Torrents/Duplicates/Members")]
    public async Task InvalidRequests_ReturnBadRequest(string path)
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
