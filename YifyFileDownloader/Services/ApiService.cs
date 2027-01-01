using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Collection;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyFileDownloader.Models.HelperModels;

namespace YifyFileDownloader.Services;

// Transitional desktop adapter. Phase 5 will replace this with CollectionOrchestrator and the common page sink.
public sealed class ApiService : IDisposable
{
    private readonly CollectionSettings settings;
    private readonly Lazy<ExternalMetadataClient> client;
    private readonly ILogger<ApiService> logger;
    private readonly IDbContextFactory<YTSDbContext> contexts;

    public ApiService(ApiSettings settings, ILogger<ApiService> logger, IDbContextFactory<YTSDbContext> contexts)
    {
        this.logger = logger;
        this.contexts = contexts;
        if (!Enum.TryParse<MovieGenre>(settings.Genres.Replace('-', '_'), true, out var genre) || !Enum.IsDefined(genre))
            throw new ArgumentException("Invalid legacy collection genre.");
        this.settings = new CollectionSettings
        {
            Endpoint = settings.Endpoint, MinimumYear = settings.MinimumYear, MinimumRating = settings.MinimumRating,
            PageSize = settings.Limit, StartPage = settings.Page, DelayMilliseconds = settings.SleepMilliseconds,
            Qualities = settings.Qualities, Genre = genre, BypassTlsValidation = settings.BypassTlsValidation
        };
        client = new(() => new ExternalMetadataClient(this.settings));
    }

    public async Task<ExternalMoviePage> GetApiMoviesResponse(int page)
    {
        var result = await client.Value.FetchAsync(page);
        var now = DateTime.UtcNow;
        await using var db = await contexts.CreateDbContextAsync();
        db.APIs.Add(new API
        {
            CreatedAt = now, UpdatedAt = now, Endpoint = settings.Endpoint,
            Name = "Movies", Payload = result.Query, Response = result.RawJson
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Received and saved metadata response for page {Page}.", page);
        return result;
    }

    public void Dispose()
    {
        if (client.IsValueCreated) client.Value.Dispose();
    }
}
