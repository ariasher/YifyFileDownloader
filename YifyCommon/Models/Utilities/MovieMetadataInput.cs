using System.ComponentModel.DataAnnotations;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;

namespace YifyCommon.Models.Utilities;

// Shared metadata input; IDs, activation, audit values and children are server-managed.
public sealed class MovieMetadataInput : IValidatableObject
{
    [Range(1, int.MaxValue)] public int MovieId { get; init; }
    [Required, StringLength(200)] public string Url { get; init; } = string.Empty;
    [Required, StringLength(100)] public string Title { get; init; } = string.Empty;
    [Required, StringLength(100)] public string EnglishTitle { get; init; } = string.Empty;
    [Required, StringLength(200)] public string LongTitle { get; init; } = string.Empty;
    [Required, StringLength(50)] public string ImdbCode { get; init; } = string.Empty;
    [Range(1900, 9999)] public int Year { get; init; }
    [Range(0d, 10d)] public double Rating { get; init; }
    [Range(0, 500)] public int Runtime { get; init; }
    [StringLength(100)] public string? Genres { get; init; }
    [Required, StringLength(20)] public string Language { get; init; } = string.Empty;

    private static readonly string[] ValidLanguages =
        Enum.GetNames<MovieLanguage>().Where(value => value != nameof(MovieLanguage.All)).ToArray();
    private static readonly string[] ValidGenres =
        EnumExtensions.GetNames<MovieGenre>("_", "-").Where(value => value != nameof(MovieGenre.All)).ToArray();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Uri.TryCreate(Url?.Trim(), UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(url.Host) || !string.IsNullOrEmpty(url.UserInfo))
        {
            yield return new ValidationResult("Movie URL must be an absolute HTTP(S) URL without credentials.", [nameof(Url)]);
        }

        if (Year > DateTime.UtcNow.Year)
            yield return new ValidationResult("Year cannot be later than the current year.", [nameof(Year)]);

        if (!double.IsFinite(Rating))
            yield return new ValidationResult("Rating must be finite.", [nameof(Rating)]);

        if (!ValidLanguages.Contains(Language?.Trim(), StringComparer.OrdinalIgnoreCase))
            yield return new ValidationResult("Unknown movie language code.", [nameof(Language)]);

        if (!string.IsNullOrWhiteSpace(Genres) &&
            Genres.Split(',', StringSplitOptions.TrimEntries).Any(genre =>
                !ValidGenres.Contains(genre, StringComparer.OrdinalIgnoreCase)))
        {
            yield return new ValidationResult("Genres must be comma-separated recognized genre names (without All).", [nameof(Genres)]);
        }
    }

    public void EnsureValid() => Validator.ValidateObject(this, new ValidationContext(this), validateAllProperties: true);

    public string NormalizedLanguage() =>
        ValidLanguages.First(value => value.Equals(Language.Trim(), StringComparison.OrdinalIgnoreCase));

    public string? NormalizedGenres() => string.IsNullOrWhiteSpace(Genres) ? null :
        string.Join(",", Genres.Split(',', StringSplitOptions.TrimEntries).Select(genre =>
            ValidGenres.First(value => value.Equals(genre, StringComparison.OrdinalIgnoreCase))));
}
