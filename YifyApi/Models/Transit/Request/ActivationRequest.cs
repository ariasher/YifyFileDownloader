using System.ComponentModel.DataAnnotations;

namespace YifyApi.Models.Transit.Request;

public sealed class ActivationRequest
{
    [Required]
    public bool? IsActive { get; init; }
}
