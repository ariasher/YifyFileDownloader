using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Linq.Expressions;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;
using YifyCommon.Repositories.Contracts;
using YifyCommon.Services.Contracts;

namespace YifyCommon.Services;

public class TorrentDetailsService(IRepositoryContainer<TorrentDetails> container, YTSDbContext dbContext)
    : Service<TorrentDetails>(container), ITorrentDetailsService
{
    private IQueryable<TorrentDetails> ScopedQuery(MetadataScope scope)
    {
        var query = _queryRepository.GetAll(true);
        return scope switch
        {
            MetadataScope.Active => query.Where(t => t.DeletedAt == null && t.IsActive == true
                && t.MovieDetails.DeletedAt == null && t.MovieDetails.IsActive == true),
            MetadataScope.Inactive => query.Where(t => t.DeletedAt == null && t.IsActive != true
                && t.MovieDetails.DeletedAt == null),
            MetadataScope.Deleted => query.Where(t => t.DeletedAt != null),
            MetadataScope.All => query,
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };
    }

    public async Task<PagedResult<TorrentDetails>> SearchAsync(int page, int limit, MetadataScope scope,
        TorrentSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        var (query, key) = FilteredQuery(scope, criteria);
        var count = await query.LongCountAsync(cancellationToken);
        var items = await query.ApplyDataOrder(criteria.Order, key).Paginate(page, limit).ToListAsync(cancellationToken);
        return new(items, count, page, limit);
    }

    public Task<List<TorrentDetails>> ExportAsync(MetadataScope scope, TorrentSearchCriteria criteria, long[]? ids,
        CancellationToken cancellationToken = default)
    {
        var (query, key) = FilteredQuery(scope, criteria);
        if (ids is not null) query = query.Where(t => ids.Contains(t.Id));
        return query.ApplyDataOrder(criteria.Order, key).Take(MetadataExportLimits.MaxRecords + 1)
            .ToListAsync(cancellationToken);
    }

    private (IQueryable<TorrentDetails> Query, Expression<Func<TorrentDetails, object>> Key) FilteredQuery(
        MetadataScope scope, TorrentSearchCriteria criteria)
    {
        if (criteria.MovieId is <= 0) throw new ArgumentOutOfRangeException(nameof(criteria.MovieId));
        if (!Enum.IsDefined(criteria.Order)) throw new ArgumentOutOfRangeException(nameof(criteria.Order));

        var query = ScopedQuery(scope);
        if (criteria.MovieId is long movieId) query = query.Where(t => t.MovieId == movieId);
        if (!string.IsNullOrWhiteSpace(criteria.Hash))
        {
            var hash = criteria.Hash.Trim().ToUpperInvariant();
            query = query.Where(t => t.Hash.ToUpper() == hash);
        }
        if (!string.IsNullOrWhiteSpace(criteria.Quality))
        {
            var quality = criteria.Quality.Trim().ToUpperInvariant();
            query = query.Where(t => t.Quality.ToUpper() == quality);
        }
        if (!string.IsNullOrWhiteSpace(criteria.Type))
        {
            var type = criteria.Type.Trim().ToUpperInvariant();
            query = query.Where(t => t.Type.ToUpper() == type);
        }

        Expression<Func<TorrentDetails, object>> key = criteria.Sort switch
        {
            TorrentSortField.Id => t => t.Id,
            TorrentSortField.CreatedAt => t => t.CreatedAt,
            TorrentSortField.Hash => t => t.Hash,
            TorrentSortField.Quality => t => t.Quality,
            TorrentSortField.Type => t => t.Type,
            TorrentSortField.MovieId => t => t.MovieId,
            _ => throw new ArgumentOutOfRangeException(nameof(criteria.Sort))
        };

        return (query, key);
    }

    public Task<TorrentDetails?> FindDetailAsync(long id, MetadataScope scope, CancellationToken cancellationToken = default) =>
        ScopedQuery(scope).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<MetadataWriteResult<TorrentDetails>> CreateAsync(TorrentCreateInput input,
        CancellationToken cancellationToken = default)
    {
        input.EnsureValid();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var movie = await dbContext.MovieDetails.SingleOrDefaultAsync(m => m.Id == input.MovieId, cancellationToken);
        if (movie is null) return new(MetadataWriteStatus.NotFound);
        if (movie.DeletedAt is not null) return new(MetadataWriteStatus.Conflict);

        var now = DateTime.UtcNow;
        var torrent = new TorrentDetails
        {
            MovieId = movie.Id, IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        ApplyMetadata(torrent, input);
        dbContext.TorrentDetails.Add(torrent);
        await SaveAndCommitAsync(transaction, true, cancellationToken);
        return new(MetadataWriteStatus.Success, torrent, Changed: true);
    }

    public async Task<MetadataWriteResult<TorrentDetails>> UpdateAsync(long id, TorrentMetadataInput input,
        CancellationToken cancellationToken = default)
    {
        input.EnsureValid();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var torrent = await LoadForWrite(id, cancellationToken);
        if (torrent is null) return new(MetadataWriteStatus.NotFound);
        if (torrent.DeletedAt is not null || torrent.MovieDetails.DeletedAt is not null)
            return new(MetadataWriteStatus.Conflict);

        ApplyMetadata(torrent, input);
        torrent.UpdatedAt = DateTime.UtcNow;
        await SaveAndCommitAsync(transaction, true, cancellationToken);
        return new(MetadataWriteStatus.Success, torrent, Changed: true);
    }

    public async Task<MetadataWriteResult<TorrentDetails>> ChangeLifecycleAsync(long id,
        MetadataLifecycleAction action, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var torrent = await LoadForWrite(id, cancellationToken);
        if (torrent is null) return new(MetadataWriteStatus.NotFound);

        var result = MetadataLifecycle.ApplyTorrent(torrent, torrent.MovieDetails.DeletedAt is not null, action, DateTime.UtcNow);
        await SaveAndCommitAsync(transaction, result.Changed, cancellationToken);
        return result;
    }

    private Task<TorrentDetails?> LoadForWrite(long id, CancellationToken token) =>
        dbContext.TorrentDetails.Include(t => t.MovieDetails).SingleOrDefaultAsync(t => t.Id == id, token);

    private async Task SaveAndCommitAsync(IDbContextTransaction transaction, bool changed, CancellationToken token)
    {
        try
        {
            if (changed) await dbContext.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private static void ApplyMetadata(TorrentDetails torrent, TorrentMetadataInput input)
    {
        torrent.URL = input.Url.Trim();
        torrent.Hash = input.Hash.Trim();
        torrent.Quality = input.Quality.Trim();
        torrent.Type = input.Type.Trim();
    }
}
