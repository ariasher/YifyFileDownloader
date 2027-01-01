using System.Text.Json.Serialization;

namespace YifyCommon.Collection;

// External wire model only. Validation of individual metadata rows belongs to the persistence boundary.
public sealed class ExternalMovie
{
    [JsonPropertyName("id")] public int? Id { get; init; }
    [JsonPropertyName("url")] public string? Url { get; init; }
    [JsonPropertyName("title")] public string? Title { get; init; }
    [JsonPropertyName("title_english")] public string? EnglishTitle { get; init; }
    [JsonPropertyName("title_long")] public string? LongTitle { get; init; }
    [JsonPropertyName("imdb_code")] public string? ImdbCode { get; init; }
    [JsonPropertyName("year")] public int? Year { get; init; }
    [JsonPropertyName("rating")] public double? Rating { get; init; }
    [JsonPropertyName("runtime")] public int? Runtime { get; init; }
    [JsonPropertyName("genres")] public List<string>? Genres { get; init; }
    [JsonPropertyName("language")] public string? Language { get; init; }
    [JsonPropertyName("torrents")] public List<ExternalTorrent>? Torrents { get; init; }
}

public sealed class ExternalTorrent
{
    [JsonPropertyName("url")] public string? Url { get; init; }
    [JsonPropertyName("hash")] public string? Hash { get; init; }
    [JsonPropertyName("quality")] public string? Quality { get; init; }
    [JsonPropertyName("type")] public string? Type { get; init; }
}

internal sealed class ExternalResponse
{
    [JsonPropertyName("status")] public string? Status { get; init; }
    [JsonPropertyName("data")] public ExternalPageData? Data { get; init; }
}

internal sealed class ExternalPageData
{
    [JsonPropertyName("movie_count")] public long? MovieCount { get; init; }
    [JsonPropertyName("limit")] public int? Limit { get; init; }
    [JsonPropertyName("page_number")] public int? PageNumber { get; init; }
    [JsonPropertyName("movies")] public List<ExternalMovie>? Movies { get; init; }
}

public sealed record ExternalMoviePage(int Page, int PageSize, long TotalCount, string Query,
    string RawJson, IReadOnlyList<ExternalMovie> Movies)
{
    public bool HasMore => TotalCount > (long)Page * PageSize;
}
