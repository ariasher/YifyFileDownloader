using Microsoft.EntityFrameworkCore;
using System.Globalization;
using YifyCommon.Extensions;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Persistence;

namespace YifyCommon.Services;

// Read-only candidate discovery; never used by the collection process.
public sealed class DuplicateReviewService(YTSDbContext db)
{
    private IQueryable<MovieDetails> Movies(bool includeDeleted)
        => db.MovieDetails.AsNoTracking().Where(movie => includeDeleted || movie.DeletedAt == null);

    private IQueryable<TorrentDetails> Torrents(bool includeDeleted)
        => db.TorrentDetails.AsNoTracking().Where(torrent => includeDeleted ||
            (torrent.DeletedAt == null && torrent.MovieDetails.DeletedAt == null));

    public Task<PagedResult<DuplicateGroup>> MovieGroupsAsync(MovieDuplicateKey kind, bool includeDeleted,
        int page, int limit, CancellationToken token = default)
    {
        var movies = Movies(includeDeleted);
        var keys = kind switch
        {
            MovieDuplicateKey.ExternalId => movies.Where(movie => movie.MId > 0).Select(movie => movie.MId.ToString()),
            MovieDuplicateKey.ImdbCode => movies.Where(movie => movie.ImdbCode != null && movie.ImdbCode.Trim().Replace("\t", "").Replace("\r", "").Replace("\n", "") != "")
                .Select(movie => movie.ImdbCode.Trim().ToUpper()),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return GroupsAsync(keys, page, limit, token);
    }

    public Task<PagedResult<DuplicateGroup>> TorrentGroupsAsync(bool includeDeleted, int page, int limit,
        CancellationToken token = default) =>
        GroupsAsync(Torrents(includeDeleted).Where(torrent => torrent.Hash != null && torrent.Hash.Trim().Replace("\t", "").Replace("\r", "").Replace("\n", "") != "")
            .Select(torrent => torrent.Hash.Trim().ToUpper()), page, limit, token);

    private static async Task<PagedResult<DuplicateGroup>> GroupsAsync(IQueryable<string> keys, int page, int limit,
        CancellationToken token)
    {
        ValidatePage(page, limit);
        var groups = keys.GroupBy(key => key).Where(group => group.LongCount() > 1)
            .Select(group => new { Key = group.Key, Count = group.LongCount() });
        var count = await groups.LongCountAsync(token);
        var skip = ((long)page - 1) * limit;
        if (skip > int.MaxValue) return new([], count, page, limit);
        var rows = await groups.OrderByDescending(group => group.Count).ThenBy(group => group.Key)
            .Skip((int)skip).Take(limit).ToListAsync(token);
        return new(rows.Select(row => new DuplicateGroup(row.Key, row.Count)).ToList(), count, page, limit);
    }

    public Task<PagedResult<MovieDetails>> MovieMembersAsync(MovieDuplicateKey kind, string key, bool includeDeleted,
        int page, int limit, CancellationToken token = default)
    {
        var movies = Movies(includeDeleted);
        if (kind == MovieDuplicateKey.ExternalId)
        {
            if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var externalId) || externalId <= 0)
                throw new ArgumentException("A positive external movie ID is required.", nameof(key));
            movies = movies.Where(movie => movie.MId == externalId);
        }
        else if (kind == MovieDuplicateKey.ImdbCode)
        {
            var normalized = Normalize(key);
            movies = movies.Where(movie => movie.ImdbCode.Trim().ToUpper() == normalized);
        }
        else throw new ArgumentOutOfRangeException(nameof(kind));
        return MembersAsync(movies, page, limit, token);
    }

    public Task<PagedResult<TorrentDetails>> TorrentMembersAsync(string key, bool includeDeleted,
        int page, int limit, CancellationToken token = default)
    {
        var normalized = Normalize(key);
        return MembersAsync(Torrents(includeDeleted).Where(torrent => torrent.Hash.Trim().ToUpper() == normalized),
            page, limit, token);
    }

    private static string Normalize(string key)
    {
        // Match SQLite's trim and upper behavior for ASCII business identifiers.
        var normalized = key.Trim(' ');
        if (normalized.Length == 0) throw new ArgumentException("A non-empty duplicate key is required.", nameof(key));
        return string.Concat(normalized.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c));
    }

    private static async Task<PagedResult<T>> MembersAsync<T>(IQueryable<T> query, int page, int limit, CancellationToken token)
        where T : class, YifyCommon.Models.DataModels.Contracts.IModel
    {
        ValidatePage(page, limit);
        var count = await query.LongCountAsync(token);
        var rows = await query.OrderBy(row => row.Id).Paginate(page, limit).ToListAsync(token);
        return new(rows, count, page, limit);
    }

    private static void ValidatePage(int page, int limit)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
    }
}
