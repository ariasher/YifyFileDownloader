namespace YifyCommon.Models.Constants;

// Deletion and activation are independent; deleted state takes precedence.
public enum MetadataScope
{
    Active,
    Inactive,
    Deleted,
    All
}
