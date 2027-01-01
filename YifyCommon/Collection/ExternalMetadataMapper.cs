using YifyCommon.Exceptions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;

namespace YifyCommon.Collection;

public static class ExternalMetadataMapper
{
    // Selection is criteria-based only. Never compare against existing DB identifiers.
    public static List<MovieDetails> Map(ExternalMoviePage page, CollectionSettings settings, DateTime runStartedAt,
        CancellationToken token = default)
    {
        if (runStartedAt.Kind != DateTimeKind.Utc) throw new ArgumentException("Run timestamp must be UTC.", nameof(runStartedAt));
        var qualities = settings.Qualities.Split(',', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var genre = settings.Genre.ToString().Replace('_', '-');
        var result = new List<MovieDetails>();

        for (var i = 0; i < page.Movies.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var movie = page.Movies[i] ?? throw Invalid(page.Page, i, "missing movie");
            // These fields must be valid to apply selection safely, even when a row is excluded.
            if (movie.Year is null or < 1900 or > 2100) throw Invalid(page.Page, i, "release year");
            if (movie.Rating is not double rating || !double.IsFinite(rating) || rating is < 0 or > 10)
                throw Invalid(page.Page, i, "rating");
            if (movie.Year < settings.MinimumYear || rating < settings.MinimumRating) continue;
            var genres = movie.Genres ?? [];
            if (genres.Any(value => string.IsNullOrWhiteSpace(value) || value.Contains(',')))
                throw Invalid(page.Page, i, "genre token");
            if (settings.Genre != MovieGenre.All && !genres.Any(value => string.Equals(value.Trim(), genre, StringComparison.OrdinalIgnoreCase)))
                continue;

            var torrents = new List<TorrentDetails>();
            foreach (var torrent in movie.Torrents ?? [])
            {
                token.ThrowIfCancellationRequested();
                if (torrent is null) throw Invalid(page.Page, i, "missing torrent");
                var quality = Required(torrent.Quality, 50, page.Page, i, "torrent quality");
                if (!qualities.Contains("All") && !qualities.Contains(quality)) continue;
                torrents.Add(new TorrentDetails
                {
                    URL = Url(torrent.Url, page.Page, i, "torrent URL"),
                    Hash = Required(torrent.Hash, 100, page.Page, i, "torrent hash"),
                    Quality = quality,
                    Type = Required(torrent.Type, 50, page.Page, i, "torrent type"),
                    CreatedAt = runStartedAt, UpdatedAt = runStartedAt, IsActive = true, DeletedByMovie = false
                });
            }

            // Preserve the desktop selection rule: no matching torrent metadata => no movie insert.
            if (torrents.Count == 0) continue;

            if (movie.Id is null or <= 0) throw Invalid(page.Page, i, "external ID");
            if (movie.Runtime is null or < 0 or > 500) throw Invalid(page.Page, i, "runtime");
            var genreCsv = genres.Count == 0 ? null : string.Join(",", genres.Select(value => value.Trim()));
            if (genreCsv?.Length > 100) throw Invalid(page.Page, i, "combined genres exceed 100 characters");

            result.Add(new MovieDetails
            {
                MId = movie.Id.Value,
                Url = Url(movie.Url, page.Page, i, "movie URL"),
                Title = Required(movie.Title, 100, page.Page, i, "title"),
                EnglishTitle = Required(movie.EnglishTitle, 100, page.Page, i, "English title"),
                LongTitle = Required(movie.LongTitle, 200, page.Page, i, "long title"),
                ImdbCode = Required(movie.ImdbCode, 50, page.Page, i, "IMDb code"),
                Year = movie.Year.Value, Rating = rating, Runtime = movie.Runtime.Value,
                Genres = genreCsv, Language = Required(movie.Language, 20, page.Page, i, "language"),
                CreatedAt = runStartedAt, UpdatedAt = runStartedAt, IsActive = true,
                Torrents = torrents
            });
        }
        return result;
    }

    private static string Required(string? value, int maxLength, int page, int index, string field)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
            throw Invalid(page, index, $"{field} is missing or exceeds {maxLength} characters");
        return value.Trim();
    }

    private static string Url(string? value, int page, int index, string field)
    {
        var text = Required(value, 200, page, index, field);
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            throw Invalid(page, index, $"{field} is not an HTTP(S) URL without credentials");
        return text;
    }

    private static ApiException Invalid(int page, int index, string reason)
        => new($"Invalid external metadata on page {page}, movie {index + 1}: {reason}.");
}
