using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Services;

// Pure domain transitions. Callers load the complete aggregate and own the transaction.
public static class MetadataLifecycle
{
    public static MetadataWriteResult<MovieDetails> ApplyMovie(MovieDetails movie, MetadataLifecycleAction action, DateTime now)
    {
        switch (action)
        {
            case MetadataLifecycleAction.Activate:
            case MetadataLifecycleAction.Deactivate:
                if (movie.DeletedAt is not null)
                    return new(MetadataWriteStatus.Conflict);

                var active = action == MetadataLifecycleAction.Activate;
                if (movie.IsActive == active) return new(MetadataWriteStatus.Success, movie);
                movie.IsActive = active;
                break;

            case MetadataLifecycleAction.SoftDelete:
                if (movie.DeletedAt is not null) return new(MetadataWriteStatus.Success, movie);
                movie.DeletedAt = now;
                foreach (var torrent in movie.Torrents.Where(torrent => torrent.DeletedAt is null))
                {
                    torrent.DeletedAt = now;
                    torrent.DeletedByMovie = true;
                    torrent.UpdatedAt = now;
                }
                break;

            case MetadataLifecycleAction.Restore:
                if (movie.DeletedAt is null) return new(MetadataWriteStatus.Success, movie);
                movie.DeletedAt = null;
                foreach (var torrent in movie.Torrents.Where(torrent => torrent.DeletedByMovie))
                {
                    torrent.DeletedAt = null;
                    torrent.DeletedByMovie = false;
                    torrent.UpdatedAt = now;
                }
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        movie.UpdatedAt = now;
        return new(MetadataWriteStatus.Success, movie, Changed: true);
    }
    public static MetadataWriteResult<TorrentDetails> ApplyTorrent(TorrentDetails torrent, bool parentDeleted,
        MetadataLifecycleAction action, DateTime now)
    {
        if (parentDeleted)
            return new(MetadataWriteStatus.Conflict);

        switch (action)
        {
            case MetadataLifecycleAction.Activate:
            case MetadataLifecycleAction.Deactivate:
                if (torrent.DeletedAt is not null) return new(MetadataWriteStatus.Conflict);
                var active = action == MetadataLifecycleAction.Activate;
                if (torrent.IsActive == active) return new(MetadataWriteStatus.Success, torrent);
                torrent.IsActive = active;
                break;

            case MetadataLifecycleAction.SoftDelete:
                if (torrent.DeletedAt is not null) return new(MetadataWriteStatus.Success, torrent);
                torrent.DeletedAt = now;
                torrent.DeletedByMovie = false;
                break;

            case MetadataLifecycleAction.Restore:
                if (torrent.DeletedAt is null) return new(MetadataWriteStatus.Success, torrent);
                torrent.DeletedAt = null;
                torrent.DeletedByMovie = false;
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        torrent.UpdatedAt = now;
        return new(MetadataWriteStatus.Success, torrent, Changed: true);
    }
}
