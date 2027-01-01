using YifyCommon.Models.DataModels;

namespace YifyTests.Fixtures;

internal static class MovieFixture
{
    internal static MovieDetails Create(int externalId, string title, bool isActive = true, double rating = 8)
    {
        var timestamp = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        return new MovieDetails
        {
            MId = externalId,
            Title = title,
            EnglishTitle = title,
            LongTitle = title,
            Url = "https://example.invalid/movie/" + externalId,
            ImdbCode = $"fixture-{externalId}",
            Year = 2024,
            Rating = rating,
            Runtime = 100,
            Genres = "Drama",
            Language = "en",
            IsActive = isActive,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Torrents = []
        };
    }

    internal static TorrentDetails AttachTorrent(MovieDetails movie)
    {
        var torrent = new TorrentDetails
        {
            Hash = "fixture-hash",
            URL = "https://example.invalid/metadata",
            Quality = "1080p",
            Type = "fixture",
            IsActive = true,
            CreatedAt = movie.CreatedAt,
            UpdatedAt = movie.UpdatedAt,
            MovieDetails = movie
        };
        movie.Torrents.Add(torrent);
        return torrent;
    }
}
