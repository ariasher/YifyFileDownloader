using System.ComponentModel.DataAnnotations;
using YifyCommon.Models.Utilities;

namespace YifyApi.Models.Transit.Request;

public class DuplicateReviewRequest
{
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int Limit { get; set; } = 10;
    public bool IncludeDeleted { get; set; }
}

public sealed class MovieDuplicateReviewRequest : DuplicateReviewRequest
{
    public MovieDuplicateKey Kind { get; set; } = MovieDuplicateKey.ExternalId;
}
