using System.Globalization;
using System.Net;
using System.Text.Json;
using YifyCommon.Exceptions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Collection;

public interface IExternalMetadataClient : IDisposable
{
    Task<ExternalMoviePage> FetchAsync(int page, CancellationToken token = default);
}

public interface IExternalMetadataClientFactory
{
    IExternalMetadataClient Create(CollectionSettings settings);
}

public sealed class ExternalMetadataClientFactory : IExternalMetadataClientFactory
{
    public IExternalMetadataClient Create(CollectionSettings settings) => new ExternalMetadataClient(settings);
}

// This client retrieves metadata only; it never follows movie/torrent URLs.
public sealed class ExternalMetadataClient : IExternalMetadataClient
{
    public const int MaxResponseBytes = 8 * 1024 * 1024;
    private readonly CollectionSettings settings;
    private readonly HttpClient http;

    public ExternalMetadataClient(CollectionSettings settings, HttpMessageHandler? handler = null)
    {
        new ApplicationSettings { Collection = settings }.EnsureValid(forExecution: true);
        this.settings = settings;
        http = new HttpClient(handler ?? CreateHandler(settings.BypassTlsValidation), disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds),
            MaxResponseContentBufferSize = MaxResponseBytes
        };
    }

    public static HttpClientHandler CreateHandler(bool bypassTlsValidation)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        // The platform selects TLS protocols. Normal certificate validation is the default.
        if (bypassTlsValidation)
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        return handler;
    }

    public async Task<ExternalMoviePage> FetchAsync(int page, CancellationToken token = default)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
        var query = BuildQuery(page);
        var uri = new UriBuilder(settings.Endpoint) { Query = query }.Uri;
        string raw;
        try
        {
            // ResponseContentRead applies timeout and buffer limit to the complete response.
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseContentRead, token);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ApiException($"Metadata endpoint returned HTTP {(int)response.StatusCode}.");
            raw = await response.Content.ReadAsStringAsync(token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new ApiException("Metadata request timed out.");
        }
        catch (HttpRequestException)
        {
            throw new ApiException("Metadata request failed or exceeded the response size limit.");
        }

        ExternalResponse? responseData;
        try { responseData = JsonSerializer.Deserialize<ExternalResponse>(raw); }
        catch (JsonException) { throw new ApiException("Metadata response was not valid JSON."); }
        var data = responseData?.Data;
        if (!string.Equals(responseData?.Status, "ok", StringComparison.OrdinalIgnoreCase) ||
            data is null || data.MovieCount is null or < 0 || data.PageNumber != page ||
            data.Limit != settings.PageSize)
            throw new ApiException("Metadata response had an invalid status or pagination envelope.");

        var movies = data.Movies ?? [];
        var total = data.MovieCount.Value;
        var preceding = (long)(page - 1) * settings.PageSize;
        // Reject a contradictory page instead of treating incomplete data as success.
        var expected = Math.Min((long)settings.PageSize, Math.Max(0, total - preceding));
        if (movies.Count != expected || movies.Any(movie => movie is null))
            throw new ApiException("Metadata response had an inconsistent movie count.");
        return new(page, settings.PageSize, total, query, raw, movies);
    }

    private string BuildQuery(int page)
    {
        var query = $"limit={settings.PageSize.ToString(CultureInfo.InvariantCulture)}&page={page.ToString(CultureInfo.InvariantCulture)}&minimum_rating={settings.MinimumRating.ToString(CultureInfo.InvariantCulture)}";
        if (settings.Genre != MovieGenre.All)
            query += "&genre=" + Uri.EscapeDataString(settings.Genre.ToString().Replace('_', '-').ToLowerInvariant());
        // Minimum year and multiple quality selections are applied during mapping rather than inventing
        // unsupported server-side query syntax. No request retries or redirect following.
        return query;
    }

    public void Dispose() => http.Dispose();
}
