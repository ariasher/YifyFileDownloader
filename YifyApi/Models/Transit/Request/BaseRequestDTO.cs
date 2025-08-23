using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using YifyApi.Models.Transit.Request.Contracts;

namespace YifyApi.Models.Transit.Request
{
    public class BaseRequestDTO : IRequestDTO
    {
        [Required]
        [DefaultValue(10)]
        public int Limit { get; set; }

        [Required]
        [DefaultValue(1)]
        public int Page { get; set; }
    }
}
