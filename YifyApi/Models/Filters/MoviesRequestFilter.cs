using System.ComponentModel;
using YifyCommon.Models.Constants;
using Swashbuckle.AspNetCore.Annotations;

namespace YifyApi.Models.Filters
{
    public class MoviesRequestFilter
    {
        [DefaultValue(5)]
        [SwaggerSchema("Minimum movie rating.")]
        public int? MinRating { get; set; }

        [DefaultValue(10)]
        [SwaggerSchema("Maximum movie rating.")]
        public int? MaxRating { get; set; }

        [DefaultValue(new string[] { "All" })]
        [SwaggerSchema("Movie languages.")]
        public string[]? Languages { get; set; }

        [DefaultValue(new string[] { nameof(MovieGenre.All) })]
        [SwaggerSchema("Movie genres.")]
        public string[]? Genres { get; set; }

        [SwaggerSchema("Movie title/Title contains.")]
        public string? Title { get; set; }

        [SwaggerSchema("Minimum movie year.")]
        public int? MinYear { get; set; }

        [SwaggerSchema("Maximum movie year.")]
        public int? MaxYear { get; set; }

        [SwaggerSchema("Minimum movie length.")]
        public int? MinLength { get; set; }

        [SwaggerSchema("Minimum movie length.")]
        public int? MaxLength { get; set; }
    }
}
