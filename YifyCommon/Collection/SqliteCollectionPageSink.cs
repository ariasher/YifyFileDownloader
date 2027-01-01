using System.Text;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Exceptions;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;

namespace YifyCommon.Collection;

public sealed class SqliteCollectionPageSink(IDbContextFactory<YTSDbContext> contexts) : ICollectionPageSink
{
    public async Task<PageCommitResult> CommitAsync(ExternalMoviePage page, CollectionSettings settings,
        DateTime runStartedAt, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        new ApplicationSettings { Collection = settings }.EnsureValid(forExecution: true);
        if (page.Page <= 0 || page.PageSize != settings.PageSize || page.TotalCount < 0 || page.Movies.Count > page.PageSize ||
            string.IsNullOrWhiteSpace(page.Query) || page.Query.Length > 400 ||
            string.IsNullOrWhiteSpace(page.RawJson) || Encoding.UTF8.GetByteCount(page.RawJson) > ExternalMetadataClient.MaxResponseBytes)
            throw new ApiException("Invalid collection page or raw response metadata.");

        var movies = ExternalMetadataMapper.Map(page, settings, runStartedAt, token);
        var now = DateTime.UtcNow;
        var raw = new API
        {
            Name = "Movies", Endpoint = settings.Endpoint, Payload = page.Query, Response = page.RawJson,
            CreatedAt = now, UpdatedAt = now, IsActive = true
        };

        await using var db = await contexts.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        db.APIs.Add(raw);
        db.MovieDetails.AddRange(movies);
        await db.SaveChangesAsync(token);
        // Once the final cancellation boundary is passed, finish the atomic commit and report its
        // counts even if cancellation arrives during commit. A cancellation before it rolls back.
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
        return new(movies.Count, movies.Sum(movie => movie.Torrents.Count));
    }
}
