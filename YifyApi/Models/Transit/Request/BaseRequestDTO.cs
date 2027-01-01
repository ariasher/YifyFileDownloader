using Swashbuckle.AspNetCore.Annotations;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using YifyApi.Models.Transit.Request.Contracts;
using YifyCommon.Models.Constants;

namespace YifyApi.Models.Transit.Request
{
    public class BaseRequestDTO : IRequestDTO
    {
        [Required]
        [DefaultValue(10)]
        [SwaggerSchema("Number of records per page.")]
        public int Limit { get; set; } = 10;

        [Required]
        [DefaultValue(1)]
        [SwaggerSchema("Page number.")]
        public int Page { get; set; } = 1;

        [SwaggerSchema("Record visibility: Active, Inactive, Deleted or All.")]
        public MetadataScope Scope { get; set; } = MetadataScope.Active;
    }
}
