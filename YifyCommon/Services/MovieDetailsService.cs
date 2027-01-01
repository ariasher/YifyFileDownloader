using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Repositories.Contracts;
using YifyCommon.Persistence;
using YifyCommon.Services.Contracts;

namespace YifyCommon.Services;

public class MovieDetailsService(IRepositoryContainer<MovieDetails> container, YTSDbContext dbContext)
    : Service<MovieDetails>(container), IMovieDetailsService
{
    private IQueryable<MovieDetails> ScopedQuery(MetadataScope scope)
    {
        var query = _queryRepository.GetAll(true);
        return scope switch
        {
            MetadataScope.Active => query.Where(movie => movie.DeletedAt == null && movie.IsActive == true),
            MetadataScope.Inactive => query.Where(movie => movie.DeletedAt == null && movie.IsActive != true),
            MetadataScope.Deleted => query.Where(movie => movie.DeletedAt != null),
            MetadataScope.All => query,
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };
    }

    public async Task<PagedResult<MovieDetails>> SearchAsync(int page, int limit, MetadataScope scope,
        Expression<Func<MovieDetails, bool>>? condition, DataOrder order,
        Expression<Func<MovieDetails, object>>[] keySelectors, CancellationToken cancellationToken = default)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));

        var query = ScopedQuery(scope);
        if (condition is not null) query = query.Where(condition);

        var count = await query.LongCountAsync(cancellationToken);
        var items = await query.ApplyDataOrder(order, keySelectors)
            .Paginate(page, limit).ToListAsync(cancellationToken);
        return new PagedResult<MovieDetails>(items, count, page, limit);
    }

    public Task<List<MovieDetails>> ExportAsync(MetadataScope scope, Expression<Func<MovieDetails, bool>>? condition,
        DataOrder order, Expression<Func<MovieDetails, object>>[] keySelectors, long[]? ids,
        CancellationToken cancellationToken = default)
    {
        var query = ScopedQuery(scope);
        if (condition is not null) query = query.Where(condition);
        if (ids is not null) query = query.Where(movie => ids.Contains(movie.Id));
        return query.ApplyDataOrder(order, keySelectors).Take(MetadataExportLimits.MaxRecords + 1)
            .ToListAsync(cancellationToken);
    }

    public Task<MovieDetails?> FindDetailAsync(long id, MetadataScope scope, CancellationToken cancellationToken = default)
    {
        var query = ScopedQuery(scope).Where(movie => movie.Id == id);

        return (scope == MetadataScope.Active
                ? query.Include(movie => movie.Torrents
                    .Where(torrent => torrent.DeletedAt == null && torrent.IsActive == true)
                    .OrderBy(torrent => torrent.Id))
                : query.Include(movie => movie.Torrents.OrderBy(torrent => torrent.Id)))
            .SingleOrDefaultAsync(cancellationToken);
    }
    public async Task<MovieDetails> CreateAsync(MovieMetadataInput input, CancellationToken cancellationToken = default)
    {
        input.EnsureValid();
        var now = DateTime.UtcNow;
        var movie = new MovieDetails
        {
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            Torrents = []
        };
        ApplyMetadata(movie, input);
        dbContext.MovieDetails.Add(movie);
        await dbContext.SaveChangesAsync(cancellationToken);
        return movie;
    }

    public async Task<MetadataWriteResult<MovieDetails>> UpdateAsync(long id, MovieMetadataInput input, CancellationToken cancellationToken = default)
    {
        input.EnsureValid();
        var movie = await dbContext.MovieDetails.SingleOrDefaultAsync(movie => movie.Id == id, cancellationToken);
        if (movie is null) return new(MetadataWriteStatus.NotFound);
        if (movie.DeletedAt is not null) return new(MetadataWriteStatus.Conflict);

        ApplyMetadata(movie, input);
        movie.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return new(MetadataWriteStatus.Success, movie);
    }

    public async Task<MetadataWriteResult<MovieDetails>> ChangeLifecycleAsync(long id, MetadataLifecycleAction action,
        CancellationToken cancellationToken = default)
    {
        // Own the read/modify/write boundary; all child and parent changes commit together.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var movie = await dbContext.MovieDetails.Include(movie => movie.Torrents)
            .SingleOrDefaultAsync(movie => movie.Id == id, cancellationToken);
        if (movie is null) return new(MetadataWriteStatus.NotFound);

        var result = MetadataLifecycle.ApplyMovie(movie, action, DateTime.UtcNow);
        try
        {
            if (result.Changed)
                await dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private static void ApplyMetadata(MovieDetails movie, MovieMetadataInput input)
    {
        movie.MId = input.MovieId;
        movie.Url = input.Url.Trim();
        movie.Title = input.Title.Trim();
        movie.EnglishTitle = input.EnglishTitle.Trim();
        movie.LongTitle = input.LongTitle.Trim();
        movie.ImdbCode = input.ImdbCode.Trim();
        movie.Year = input.Year;
        movie.Rating = input.Rating;
        movie.Runtime = input.Runtime;
        movie.Genres = input.NormalizedGenres();
        movie.Language = input.NormalizedLanguage();
    }
}
