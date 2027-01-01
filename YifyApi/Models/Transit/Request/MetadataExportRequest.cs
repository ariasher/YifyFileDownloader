using System.ComponentModel.DataAnnotations;
using YifyApi.Models.Filters;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;

namespace YifyApi.Models.Transit.Request;

public enum ExportFormat { Csv, Xml, Json }

public class MetadataExportRequest : IValidatableObject
{
    [Required] public ExportFormat? Format { get; set; }
    public MetadataScope Scope { get; set; } = MetadataScope.Active;
    [MaxLength(MetadataExportLimits.MaxSelection)] public long[]? Ids { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Format.HasValue && !Enum.IsDefined(Format.Value))
            yield return new("Invalid export format.", [nameof(Format)]);
        if (!Enum.IsDefined(Scope))
            yield return new("Invalid visibility scope.", [nameof(Scope)]);
        if (Ids is not null && (Ids.Length == 0 || Ids.Any(id => id <= 0) || Ids.Distinct().Count() != Ids.Length))
            yield return new("Selection must contain distinct positive IDs.", [nameof(Ids)]);
    }
}

public sealed class MovieExportRequest : MetadataExportRequest
{
    public MoviesRequestFilter? Filter { get; set; }
}

public sealed class TorrentExportRequest : MetadataExportRequest
{
    [Range(typeof(long), "1", "9223372036854775807")] public long? MovieId { get; set; }
    [StringLength(100)] public string? Hash { get; set; }
    [StringLength(50)] public string? Quality { get; set; }
    [StringLength(50)] public string? Type { get; set; }
    public TorrentSortField Sort { get; set; } = TorrentSortField.Id;
    public DataOrder Order { get; set; } = DataOrder.Ascending;

    public override IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var error in base.Validate(context)) yield return error;
        if (!Enum.IsDefined(Sort) || !Enum.IsDefined(Order))
            yield return new("Invalid ordering.", [nameof(Sort), nameof(Order)]);
    }
}
