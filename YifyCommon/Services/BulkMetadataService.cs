using Microsoft.EntityFrameworkCore;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.DataModels.Contracts;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;

namespace YifyCommon.Services;

// Explicit bounded selection only. Domain conflicts reject the entire batch.
public sealed class BulkMetadataService(YTSDbContext dbContext)
{
    public Task<BulkLifecycleResult> ChangeMoviesAsync(BulkLifecycleRequest request, CancellationToken token = default) =>
        ExecuteAsync<MovieDetails>(request,
            (ids, ct) => dbContext.MovieDetails.Where(movie => ids.Contains(movie.Id))
                .Include(movie => movie.Torrents).ToListAsync(ct),
            MetadataLifecycle.ApplyMovie, token);

    public Task<BulkLifecycleResult> ChangeTorrentsAsync(BulkLifecycleRequest request, CancellationToken token = default) =>
        ExecuteAsync<TorrentDetails>(request,
            (ids, ct) => dbContext.TorrentDetails.Where(torrent => ids.Contains(torrent.Id))
                .Include(torrent => torrent.MovieDetails).ToListAsync(ct),
            (torrent, action, now) => MetadataLifecycle.ApplyTorrent(torrent, torrent.MovieDetails.DeletedAt is not null, action, now),
            token);

    private async Task<BulkLifecycleResult> ExecuteAsync<T>(BulkLifecycleRequest request,
        Func<long[], CancellationToken, Task<List<T>>> load,
        Func<T, MetadataLifecycleAction, DateTime, MetadataWriteResult<T>> apply,
        CancellationToken token) where T : class, IModel
    {
        request.EnsureValid();
        var ids = request.Ids!;
        var action = request.Action!.Value;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(token);
        try
        {
            var entities = (await load(ids, token)).ToDictionary(entity => entity.Id);
            var now = DateTime.UtcNow;
            var outcomes = new List<BulkItemResult>(ids.Length);

            foreach (var id in ids)
            {
                token.ThrowIfCancellationRequested();
                if (!entities.TryGetValue(id, out var entity))
                {
                    outcomes.Add(new(id, BulkItemStatus.NotFound));
                    continue;
                }

                var result = apply(entity, action, now);
                var status = result.Status switch
                {
                    MetadataWriteStatus.Success when result.Changed => BulkItemStatus.Applied,
                    MetadataWriteStatus.Success => BulkItemStatus.Unchanged,
                    MetadataWriteStatus.Conflict => BulkItemStatus.Conflict,
                    MetadataWriteStatus.NotFound => BulkItemStatus.NotFound,
                    _ => throw new InvalidOperationException("Unknown lifecycle result.")
                };
                outcomes.Add(new(id, status));
            }

            if (outcomes.Any(item => item.Status is BulkItemStatus.Conflict or BulkItemStatus.NotFound))
            {
                dbContext.ChangeTracker.Clear();
                await transaction.RollbackAsync(token);
                return new(false, action, outcomes.Select(item => item.Status == BulkItemStatus.Applied
                    ? item with { Status = BulkItemStatus.NotApplied } : item).ToList());
            }

            if (outcomes.Any(item => item.Status == BulkItemStatus.Applied))
                await dbContext.SaveChangesAsync(token);

            await transaction.CommitAsync(token);
            return new(true, action, outcomes);
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }
}
