using YifyCommon.Models.Constants;

namespace YifyCommon.Models.Utilities;

public sealed record TorrentSearchCriteria(
    long? MovieId = null, string? Hash = null, string? Quality = null, string? Type = null,
    TorrentSortField Sort = TorrentSortField.Id, DataOrder Order = DataOrder.Ascending);
