using System.ComponentModel.DataAnnotations;
using YifyCommon.Models.Constants;

namespace YifyApi.Models.Transit.Request;

public sealed class TorrentListRequest : BaseRequestDTO
{
    [Range(typeof(long), "1", "9223372036854775807")] public long? MovieId { get; set; }
    [StringLength(100)] public string? Hash { get; set; }
    [StringLength(50)] public string? Quality { get; set; }
    [StringLength(50)] public string? Type { get; set; }
    public TorrentSortField Sort { get; set; } = TorrentSortField.Id;
    public DataOrder Order { get; set; } = DataOrder.Ascending;
}
