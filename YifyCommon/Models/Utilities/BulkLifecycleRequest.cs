using System.ComponentModel.DataAnnotations;
using YifyCommon.Models.Constants;

namespace YifyCommon.Models.Utilities;

public sealed class BulkLifecycleRequest : IValidatableObject
{
    public const int MaxRecords = 100;

    [Required, MinLength(1), MaxLength(MaxRecords)]
    public long[]? Ids { get; init; }

    [Required]
    public MetadataLifecycleAction? Action { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Ids is not null && (Ids.Any(id => id <= 0) || Ids.Distinct().Count() != Ids.Length))
            yield return new ValidationResult("Record IDs must be positive and distinct.", [nameof(Ids)]);

        if (Action.HasValue && !Enum.IsDefined(Action.Value))
            yield return new ValidationResult("Invalid lifecycle action.", [nameof(Action)]);
    }

    public void EnsureValid() => Validator.ValidateObject(this, new ValidationContext(this), validateAllProperties: true);
}
