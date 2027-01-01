using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Repositories.Contracts;
using YifyCommon.Services.Contracts;

namespace YifyCommon.Services;

public class MovieDetailsService(IRepositoryContainer<MovieDetails> container)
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
}
