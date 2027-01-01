using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using YifyCommon.Models.Utilities;

namespace YifyTests.Integration;

[CollectionDefinition("Configuration API", DisableParallelization = true)]
public class ConfigurationApiCollection : ICollectionFixture<LocalApiFixture> { }

[Collection("Configuration API")]
public sealed class ConfigurationApiTests(LocalApiFixture fixture)
{
    private const string Path = "/api/v1/Configuration";

    private static async Task<JsonDocument> Read(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static ApplicationSettings Configured() => new()
    {
        Collection = new CollectionSettings { Endpoint = "https://example.invalid/metadata", BypassTlsValidation = true },
        Logging = new FileLoggingSettings { MinimumLevel = FileLogLevel.Debug }
    };

    [Fact]
    public async Task GetUpdateAndConflict_ReturnCurrentRevisionAndExecutionValidation()
    {
        using var client = fixture.CreateClient();
        using var initialResponse = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);
        Assert.True(initialResponse.Headers.CacheControl!.NoStore);
        using var initial = await Read(initialResponse);
        var start = initial.RootElement.GetProperty("data");
        Assert.Equal(0L, start.GetProperty("revision").GetInt64());
        Assert.Equal(JsonValueKind.Null, start.GetProperty("updatedAt").ValueKind);
        Assert.False(start.GetProperty("executionSettingsValid").GetBoolean());
        Assert.NotEmpty(start.GetProperty("executionValidationErrors").EnumerateArray());
        Assert.False(start.GetProperty("settings").GetProperty("collection").GetProperty("bypassTlsValidation").GetBoolean());

        using var update = await client.PutAsJsonAsync(Path, new { expectedRevision = 0, settings = Configured() });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var updated = await Read(update);
        var data = updated.RootElement.GetProperty("data");
        Assert.Equal(1L, data.GetProperty("revision").GetInt64());
        Assert.True(data.GetProperty("executionSettingsValid").GetBoolean());
        Assert.Empty(data.GetProperty("executionValidationErrors").EnumerateArray());
        Assert.True(data.GetProperty("settings").GetProperty("collection").GetProperty("bypassTlsValidation").GetBoolean());
        Assert.Equal("Debug", data.GetProperty("settings").GetProperty("logging").GetProperty("minimumLevel").GetString());
        Assert.NotEqual(JsonValueKind.Null, data.GetProperty("updatedAt").ValueKind);

        using var stale = await client.PutAsJsonAsync(Path, new { expectedRevision = 0, settings = new ApplicationSettings() });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var conflict = await Read(stale);
        Assert.Equal(1L, conflict.RootElement.GetProperty("data").GetProperty("revision").GetInt64());
        using var persisted = await client.GetAsync(Path);
        using var current = await Read(persisted);
        Assert.Equal("https://example.invalid/metadata", current.RootElement.GetProperty("data")
            .GetProperty("settings").GetProperty("collection").GetProperty("endpoint").GetString());
    }

    [Fact]
    public async Task InvalidCompleteDocumentCannotChangeStoredSettings()
    {
        using var client = fixture.CreateClient();
        using var before = await client.GetAsync(Path);
        using var baseline = await Read(before);
        var revision = baseline.RootElement.GetProperty("data").GetProperty("revision").GetInt64();
        var invalid = Configured() with { Collection = Configured().Collection with { PageSize = 51, Endpoint = "file:///invalid" } };
        using var invalidResponse = await client.PutAsJsonAsync(Path, new { expectedRevision = revision, settings = invalid });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var errors = await Read(invalidResponse);
        Assert.Equal(2, errors.RootElement.GetProperty("data").GetArrayLength());
        using var after = await client.GetAsync(Path);
        using var final = await Read(after);
        Assert.Equal(revision, final.RootElement.GetProperty("data").GetProperty("revision").GetInt64());
    }

    [Fact]
    public async Task MissingFieldsUnknownFieldsAndInvalidRevisionAreRejected()
    {
        using var client = fixture.CreateClient();
        using var incomplete = await client.PutAsJsonAsync(Path, new { expectedRevision = 0, settings = new { collection = new { endpoint = "" }, logging = new { } } });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        using var missingRevision = await client.PutAsJsonAsync(Path, new { settings = Configured() });
        Assert.Equal(HttpStatusCode.BadRequest, missingRevision.StatusCode);
        using var extra = await client.PutAsJsonAsync(Path, new { expectedRevision = 0, settings = Configured(), databasePath = "not-allowed" });
        Assert.Equal(HttpStatusCode.BadRequest, extra.StatusCode);
        using var negative = await client.PutAsJsonAsync(Path, new { expectedRevision = -1, settings = Configured() });
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
    }
}
