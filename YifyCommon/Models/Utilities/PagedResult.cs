namespace YifyCommon.Models.Utilities;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, long TotalCount, int Page, int Limit);
