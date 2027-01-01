using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using YifyApi.Models.DTOs;
using YifyApi.Models.Transit.Request;
using YifyApi.Utilities.Helpers;

namespace YifyTests.Integration;

[CollectionDefinition("Metadata export API", DisableParallelization = true)]
public class MetadataExportCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Metadata export API")]
public class MetadataExportApiTests(LocalApiFixture fixture)
{
    private const string Movies = "/api/v1/Data/Movies/Export";
    private const string Torrents = "/api/v1/Data/Torrents/Export";

    [Fact]
    public async Task JsonMovieExport_UsesFilterAndScopeAndIgnoresListPagination()
    {
        using var client = fixture.CreateClient();
        using var response = await client.PostAsJsonAsync(Movies, new { format = "Json", filter = new { title = "Alpha" } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("movies-", response.Content.Headers.ContentDisposition!.FileName!);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var movie = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Contains("Alpha", movie.GetProperty("title").GetString()!);
        Assert.True(movie.TryGetProperty("movieId", out _));
        Assert.False(movie.TryGetProperty("torrents", out _));
    }

    [Fact]
    public async Task CsvAndXmlExports_UseStableColumnsAndCorrectContentTypes()
    {
        using var client = fixture.CreateClient();
        using var csv = await client.PostAsJsonAsync(Movies, new { format = "Csv", filter = new { title = "not-found-export-fixture" } });
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        Assert.Equal(string.Join(",", MetadataExportFile.MovieColumns) + "\r\n", await csv.Content.ReadAsStringAsync());

        using var xml = await client.PostAsJsonAsync(Torrents, new { format = "Xml", scope = "All" });
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Equal("application/xml", xml.Content.Headers.ContentType!.MediaType);
        var document = XDocument.Parse(await xml.Content.ReadAsStringAsync());
        Assert.Equal("torrents", document.Root!.Name.LocalName);
        Assert.NotEmpty(document.Root.Elements("record"));
        foreach (var row in document.Root.Elements("record"))
            Assert.Equal(MetadataExportFile.TorrentColumns, row.Elements().Select(e => e.Name.LocalName));
    }

    [Fact]
    public async Task SelectionMustBeCompleteAndValid()
    {
        using var client = fixture.CreateClient();
        using var list = await client.GetAsync("/api/v1/Data/Movies?scope=All");
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("data").EnumerateArray().First().GetProperty("id").GetInt64();
        using var valid = await client.PostAsJsonAsync(Movies, new { format = "Json", scope = "All", ids = new[] { id } });
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        using var data = JsonDocument.Parse(await valid.Content.ReadAsStringAsync());
        Assert.Equal(id, Assert.Single(data.RootElement.EnumerateArray()).GetProperty("id").GetInt64());
        using var missing = await client.PostAsJsonAsync(Movies, new { format = "Json", scope = "All", ids = new[] { id, 999999L } });
        Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        foreach (var ids in new[] { Array.Empty<long>(), new[] { id, id }, new[] { 0L },
            Enumerable.Range(1, 1001).Select(i => (long)i).ToArray() })
        {
            using var invalid = await client.PostAsJsonAsync(Movies, new { format = "Csv", ids });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        using var badFormat = await client.PostAsJsonAsync(Movies, new { format = 99 });
        Assert.Equal(HttpStatusCode.BadRequest, badFormat.StatusCode);
    }

    [Fact]
    public void CsvProtectsFormulaStringsAndEscapesQuotesWithoutMutatingJson()
    {
        var rows = new[] { new MovieDTO { Title = "=1+1", EnglishTitle = "comma, quote\" and\nnewline", Rating = 6.5 } };
        var csv = MetadataExportFile.Create(rows, ExportFormat.Csv, "movies", MetadataExportFile.MovieColumns, default);
        var text = System.Text.Encoding.UTF8.GetString(csv.Bytes);
        Assert.Contains("\"'=1+1\"", text);
        Assert.Contains("\"comma, quote\"\" and\nnewline\"", text);
        Assert.Contains("\"6.5\"", text);
        var json = MetadataExportFile.Create(rows, ExportFormat.Json, "movies", MetadataExportFile.MovieColumns, default);
        using var document = JsonDocument.Parse(json.Bytes);
        Assert.Equal("=1+1", document.RootElement[0].GetProperty("title").GetString());
    }
}
