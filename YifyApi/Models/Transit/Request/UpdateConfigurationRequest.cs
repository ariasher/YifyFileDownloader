using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using YifyCommon.Models.Utilities;

namespace YifyApi.Models.Transit.Request;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateConfigurationRequest
{
    [Required]
    [Range(typeof(long), "0", "9223372036854775807")]
    public long? ExpectedRevision { get; set; }

    [Required] public ApplicationSettings? Settings { get; set; }
}
