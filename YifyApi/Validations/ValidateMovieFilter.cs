using YifyApi.Models.Constants;
using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Validations;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;

namespace YifyApi.Validations
{
    public class ValidateMovieFilter
    {
        private const int MIN_RATING = 5;
        private const int MAX_RATING = 10;

        private const int MIN_YEAR = 1900;
        private static readonly int MAX_YEAR = DateTime.UtcNow.Year;

        private const int MIN_LENGTH = 0;
        private const int MAX_LENGTH = 500;

        private const int MAX_LANGUAGES = 20;
        private const int MAX_GENRES = 20;
        private const int MAX_TITLE_LENGTH = 200;

        private const int MAX_SORTING_FIELDS = 5;
        private readonly List<string> ACCEPTABLE_FIELDS = EnumExtensions.GetNames<MovieSortingFields>();

        private readonly string MIN_RATING_MESSAGE = $"Minimum rating should be {MIN_RATING}.";
        private readonly string MAX_RATING_MESSAGE = $"Maximum rating should be {MAX_RATING}.";
        private readonly string MIN_MAX_RATING_MESSAGE = $"Rating should be in range {MIN_RATING} to {MAX_RATING}.";

        private readonly string MIN_YEAR_MESSAGE = $"Minimum year should be {MIN_YEAR}.";
        private readonly string MAX_YEAR_MESSAGE = $"Maximum year should be {MAX_YEAR}.";
        private readonly string MIN_MAX_YEAR_MESSAGE = $"Year should be in range {MIN_YEAR} to {MAX_YEAR}.";

        private readonly string MIN_LENGTH_MESSAGE = $"Minimum length should be {MIN_LENGTH}.";
        private readonly string MAX_LENGTH_MESSAGE = $"Maximum length should be {MAX_LENGTH}.";
        private readonly string MIN_MAX_LENGTH_MESSAGE = $"Length should be in range {MIN_LENGTH} to {MAX_LENGTH}.";

        private readonly string MAX_LANGUAGES_MESSAGE = $"Maximum number of languages allowed is {MAX_LANGUAGES}.";
        private readonly string MAX_GENRES_MESSAGE = $"Maximum number of genres allowed is {MAX_GENRES}.";
        private readonly string MAX_TITLE_MESSAGE = $"Maximum length of title should be {MAX_TITLE_LENGTH}.";
        private readonly string MAX_SORTING_FIELDS_MESSAGE = $"Maximum number of sorting fields allowed is {MAX_SORTING_FIELDS}.";

        private readonly string LANGUAGE_INVALID_MESSAGE = "Language {0} is invalid.";
        private readonly string GENRE_INVALID_MESSAGE = "Genre {0} is invalid.";

        private readonly string DATA_ORDERING_INVALID_MESSAGE = "Data Ordering {0} is invalid.";
        private readonly string SORT_FIELDS_INVALID_MESSAGE = "Sort Field {0} is invalid.";

        private readonly MoviesRequestFilter _filter;

        public ValidateMovieFilter(MoviesRequestFilter filter)
        {
            _filter = filter;
        }

        public ValidationResult Validate()
        {
            var result = ValidationResult.GetDefaultResult();

            // Validate rating
            if (_filter.MinRating.HasValue && (_filter.MinRating.Value < MIN_RATING || _filter.MinRating.Value > MAX_RATING))
            {
                result.Errors!.Add(MIN_MAX_RATING_MESSAGE);
                result.Status = false;
            }

            if (_filter.MaxRating.HasValue && (_filter.MaxRating.Value < MIN_RATING || _filter.MaxRating.Value > MAX_RATING))
            {
                result.Errors!.Add(MIN_MAX_RATING_MESSAGE);
                result.Status = false;
            }

            if (_filter.MinRating.HasValue
                && _filter.MaxRating.HasValue
                && _filter.MinRating.Value > _filter.MaxRating.Value)
            {
                result.Errors!.Add(MIN_MAX_RATING_MESSAGE);
                result.Status = false;
            }

            // Validate year
            if (_filter.MinYear.HasValue && (_filter.MinYear.Value < MIN_YEAR || _filter.MinYear.Value > MAX_YEAR))
            {
                result.Errors!.Add(MIN_MAX_YEAR_MESSAGE);
                result.Status = false;
            }

            if (_filter.MaxYear.HasValue && (_filter.MaxYear.Value < MIN_YEAR || _filter.MaxYear.Value > MAX_YEAR))
            {
                result.Errors!.Add(MIN_MAX_YEAR_MESSAGE);
                result.Status = false;
            }

            if (_filter.MinYear.HasValue
                && _filter.MaxYear.HasValue
                && _filter.MinYear.Value > _filter.MaxYear.Value)
            {
                result.Errors!.Add(MIN_MAX_YEAR_MESSAGE);
                result.Status = false;
            }

            // Validate length
            if (_filter.MinLength.HasValue && (_filter.MinLength.Value < MIN_LENGTH || _filter.MinLength.Value > MAX_LENGTH))
            {
                result.Errors!.Add(MIN_MAX_LENGTH_MESSAGE);
                result.Status = false;
            }

            if (_filter.MaxLength.HasValue && (_filter.MaxLength.Value < MIN_LENGTH || _filter.MaxLength.Value > MAX_LENGTH))
            {
                result.Errors!.Add(MIN_MAX_LENGTH_MESSAGE);
                result.Status = false;
            }

            if (_filter.MinLength.HasValue
                && _filter.MaxLength.HasValue
                && _filter.MinLength.Value > _filter.MaxLength.Value)
            {
                result.Errors!.Add(MIN_MAX_LENGTH_MESSAGE);
                result.Status = false;
            }

            // Validate languages
            if (_filter.Languages != null && _filter.Languages.Length > MAX_LANGUAGES)
            {
                result.Errors!.Add(MAX_LANGUAGES_MESSAGE);
                result.Status = false;
            }

            var languages = EnumExtensions.GetNames<MovieLanguage>("_", "-");
            if (_filter.Languages != null)
            {
                for (int i = 0; i < _filter.Languages.Length; ++i)
                {
                    if (!languages.Contains(_filter.Languages[i]))
                    {
                        result.Errors!.Add(string.Format(LANGUAGE_INVALID_MESSAGE, _filter.Languages[i]));
                        result.Status = false;
                    }
                }
            }

            // Validate genres
            if (_filter.Genres != null && _filter.Genres.Length > MAX_GENRES)
            {
                result.Errors!.Add(MAX_GENRES_MESSAGE);
                result.Status = false;
            }

            var genres = EnumExtensions.GetNames<MovieGenre>("_", "-");
            if (_filter.Genres != null)
            {
                for (int i = 0; i < _filter.Genres.Length; ++i)
                {
                    if (!genres.Contains(_filter.Genres[i]))
                    {
                        result.Errors!.Add(string.Format(GENRE_INVALID_MESSAGE, _filter.Genres[i]));
                        result.Status = false;
                    }
                }
            }

            // Validate title
            if (!string.IsNullOrWhiteSpace(_filter.Title) && _filter.Title.Length > MAX_TITLE_LENGTH)
            {
                result.Errors!.Add(MAX_TITLE_MESSAGE);
                result.Status = false;
            }

            // Validate sorting criteria
            if (_filter.SortingFilter != null)
            {
                var dataOrderings = EnumExtensions.GetNames<DataOrder>();
                if (!string.IsNullOrWhiteSpace(_filter.SortingFilter.DataOrder)
                    && !dataOrderings.Contains(_filter.SortingFilter.DataOrder))
                {
                    result.Errors!.Add(string.Format(DATA_ORDERING_INVALID_MESSAGE, _filter.SortingFilter.DataOrder));
                    result.Status = false;
                }

                if (_filter.SortingFilter.Fields != null && _filter.SortingFilter.Fields.Length > MAX_SORTING_FIELDS)
                {
                    result.Errors!.Add(MAX_SORTING_FIELDS_MESSAGE);
                    result.Status = false;
                }

                if (_filter.SortingFilter.Fields != null)
                {
                    for (int i = 0; i < _filter.SortingFilter.Fields.Length; ++i)
                    {
                        if (!ACCEPTABLE_FIELDS.Contains(_filter.SortingFilter.Fields[i]))
                        {
                            result.Errors!.Add(string.Format(SORT_FIELDS_INVALID_MESSAGE, _filter.SortingFilter.Fields[i]));
                            result.Status = false;
                        }
                    }
                }
            }

            return result;
        }

        public void CleanUp()
        {
            if (_filter.MinRating.HasValue || _filter.MaxRating.HasValue)
            {
                var minRating = _filter.MinRating.HasValue ? _filter.MinRating.Value : MIN_RATING;
                var maxRating = _filter.MaxRating.HasValue ? _filter.MaxRating.Value : MAX_RATING;

                _filter.MinRating = minRating;
                _filter.MaxRating = maxRating;
            }

            if (_filter.MinYear.HasValue || _filter.MaxYear.HasValue)
            {
                var minYear = _filter.MinYear.HasValue ? _filter.MinYear.Value : MIN_YEAR;
                var maxYear = _filter.MaxYear.HasValue ? _filter.MaxYear.Value : MAX_YEAR;

                _filter.MinYear = minYear;
                _filter.MaxYear = maxYear;
            }

            if (_filter.MinLength.HasValue || _filter.MaxLength.HasValue)
            {
                var minLength = _filter.MinLength.HasValue ? _filter.MinLength.Value : MIN_LENGTH;
                var maxLength = _filter.MaxLength.HasValue ? _filter.MaxLength.Value : MAX_LENGTH;

                _filter.MinLength = minLength;
                _filter.MaxLength = maxLength;
            }

            if (_filter.Languages != null && _filter.Languages.Count() > 0)
            {
                if (_filter.Languages.Contains(MovieLanguage.All.Name()))
                {
                    _filter.Languages = new string[] { MovieLanguage.All.Name() };
                }
            }

            if (_filter.Genres != null && _filter.Genres.Count() > 0)
            {
                if (_filter.Genres.Contains(MovieGenre.All.Name()))
                {
                    _filter.Genres = new string[] { MovieGenre.All.Name() };
                }
            }

            if (_filter.Languages is { Length: 0 }) _filter.Languages = null;
            if (_filter.Genres is { Length: 0 }) _filter.Genres = null;

            _filter.Title = _filter.Title?.Trim().ToUpperInvariant();

            if (_filter.SortingFilter == null)
            {
                _filter.SortingFilter = new SortingFilter();
            }

            _filter.SortingFilter.DataOrder = string.IsNullOrWhiteSpace(_filter.SortingFilter.DataOrder) ? DataOrder.Ascending.Name() : _filter.SortingFilter.DataOrder.Trim();

            if (_filter.SortingFilter.Fields is null or { Length: 0 })
            {
                _filter.SortingFilter.Fields = [nameof(MovieDetails.Id)];
            }
        }
    }
}
