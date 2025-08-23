using System.ComponentModel;
using YifyCommon.Models.Constants;
using Swashbuckle.AspNetCore.Annotations;
using System.ComponentModel.DataAnnotations;

namespace YifyApi.Models.Filters
{
    public class MoviesRequestFilter
    {
        [Range(5,10)]
        [SwaggerSchema("Minimum movie rating.")]
        public int? MinRating { get; set; }

        [Range(5,10)]
        [SwaggerSchema("Maximum movie rating.")]
        public int? MaxRating { get; set; }

        [MaxLength(20)]
        [SwaggerSchema("Movie languages.")]
        public string[]? Languages { get; set; }

        [MaxLength(20)]
        [SwaggerSchema("Movie genres.")]
        public string[]? Genres { get; set; }

        [MaxLength(200)]
        [SwaggerSchema("Movie title/Title contains.")]
        public string? Title { get; set; }

        [Range(1900, 2100)]
        [SwaggerSchema("Minimum movie year.")]
        public int? MinYear { get; set; }

        [Range(1900,2100)]
        [SwaggerSchema("Maximum movie year.")]
        public int? MaxYear { get; set; }

        [Range(0, 500)]
        [SwaggerSchema("Minimum movie length.")]
        public int? MinLength { get; set; }

        [Range(0, 500)]
        [SwaggerSchema("Minimum movie length.")]
        public int? MaxLength { get; set; }

        public SortingFilter? SortingFilter { get; set; }
    }
}
