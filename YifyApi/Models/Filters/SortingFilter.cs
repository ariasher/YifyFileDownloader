using Swashbuckle.AspNetCore.Annotations;

namespace YifyApi.Models.Filters
{
    public class SortingFilter
    {
        [SwaggerSchema("Fields which can be used for ordering.")]
        public string[]? Fields { get; set; }

        [SwaggerSchema("Data Ordering - Ascending, Descending")]
        public string? DataOrder { get; set; }
    }
}
