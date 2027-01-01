namespace YifyCommon.Models.Utilities;

public enum MetadataWriteStatus
{
    Success,
    NotFound,
    Conflict
}

public sealed record MetadataWriteResult<T>(MetadataWriteStatus Status, T? Entity = default) where T : class;
