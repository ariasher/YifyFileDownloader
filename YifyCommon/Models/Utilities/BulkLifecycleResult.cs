using YifyCommon.Models.Constants;

namespace YifyCommon.Models.Utilities;

public enum BulkItemStatus
{
    Applied,
    Unchanged,
    NotFound,
    Conflict,
    NotApplied
}

public sealed record BulkItemResult(long Id, BulkItemStatus Status);

public sealed record BulkLifecycleResult(
    bool Committed, MetadataLifecycleAction Action, IReadOnlyList<BulkItemResult> Items)
{
    public int RequestedCount => Items.Count;
    public int ChangedCount => Committed ? Items.Count(item => item.Status == BulkItemStatus.Applied) : 0;
}
