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
        DateTime runStartedAt, CancellationToken token, Guid? executionId = null)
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
        var movieCount = movies.Count;
        var torrentCount = movies.Sum(movie => movie.Torrents.Count);
        if (executionId is Guid id)
        {
            var run = await db.CollectionExecutions.SingleAsync(row => row.Id == id, token);
            if (run.State != CollectionExecutionState.Running || !run.HasMore || run.NextPage != page.Page)
                throw new InvalidOperationException("Collection checkpoint no longer matches the page.");
            run.NextPage = (long)page.Page + 1;
            run.PagesCommitted = checked(run.PagesCommitted + 1);
            run.MoviesCommitted = checked(run.MoviesCommitted + movieCount);
            run.TorrentsCommitted = checked(run.TorrentsCommitted + torrentCount);
            run.HasMore = page.HasMore;
            run.UpdatedAt = now;
        }
        db.APIs.Add(raw);
        db.MovieDetails.AddRange(movies);
        await db.SaveChangesAsync(token);
        // Once the final cancellation boundary is passed, finish the atomic commit and report its
        // counts even if cancellation arrives during commit. A cancellation before it rolls back.
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
        return new(movieCount, torrentCount);
    }
}
