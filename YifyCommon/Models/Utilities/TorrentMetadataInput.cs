using System.ComponentModel.DataAnnotations;

namespace YifyCommon.Models.Utilities;

public class TorrentMetadataInput : IValidatableObject
{
    [Required, StringLength(200)] public string Url { get; init; } = string.Empty;
    [Required, StringLength(100)] public string Hash { get; init; } = string.Empty;
    [Required, StringLength(50)] public string Quality { get; init; } = string.Empty;
    [Required, StringLength(50)] public string Type { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Uri.TryCreate(Url?.Trim(), UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(url.Host) || !string.IsNullOrEmpty(url.UserInfo))
        {
            yield return new ValidationResult("Torrent URL must be an absolute HTTP(S) URL without credentials.", [nameof(Url)]);
        }
    }

    public void EnsureValid() => Validator.ValidateObject(this, new ValidationContext(this), validateAllProperties: true);
}

public sealed class TorrentCreateInput : TorrentMetadataInput
{
    [Range(typeof(long), "1", "9223372036854775807")]
    public long MovieId { get; init; }
}
