using AutoMapper;
using System.Linq.Expressions;
using YifyApi.Models.Constants;
using YifyApi.Models.DTOs;
using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Services.Contracts;

namespace YifyApi.Utilities.Helpers.ControllerHelpers;

public class DataControllerHelper(IMovieDetailsService movies, IMapper mapper)
{
    public async Task<PagedResult<MovieDTO>> GetMovies(BaseRequestDTO request, MoviesRequestFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        var order = filter?.SortingFilter?.DataOrder is { } value ? Enum.Parse<DataOrder>(value) : DataOrder.Ascending;
        var keys = filter?.SortingFilter is { } sorting ? GetKeySelectors(sorting) : [];

        var result = await movies.SearchAsync(request.Page, request.Limit, request.Scope,
            filter is null ? null : GetFilterExpressionTree(filter), order, keys, cancellationToken);

        return new PagedResult<MovieDTO>(mapper.Map<List<MovieDTO>>(result.Items), result.TotalCount, result.Page, result.Limit);
    }

    public async Task<List<MovieDTO>> ExportMovies(MetadataScope scope, MoviesRequestFilter? filter, long[]? ids,
        CancellationToken token)
    {
        var order = filter?.SortingFilter?.DataOrder is { } value ? Enum.Parse<DataOrder>(value) : DataOrder.Ascending;
        var keys = filter?.SortingFilter is { } sorting ? GetKeySelectors(sorting) : [];
        return mapper.Map<List<MovieDTO>>(await movies.ExportAsync(scope,
            filter is null ? null : GetFilterExpressionTree(filter), order, keys, ids, token));
    }

    public async Task<MovieWithTorrentDTO?> GetMovie(long id, MetadataScope scope, CancellationToken token = default)
    {
        var movie = await movies.FindDetailAsync(id, scope, token);
        return movie is null ? null : mapper.Map<MovieWithTorrentDTO>(movie);
    }

    public async Task<MovieDTO> CreateMovie(MovieMetadataInput input, CancellationToken token) =>
        mapper.Map<MovieDTO>(await movies.CreateAsync(input, token));

    public async Task<MetadataWriteResult<MovieDTO>> UpdateMovie(long id, MovieMetadataInput input, CancellationToken token)
    {
        var result = await movies.UpdateAsync(id, input, token);
        return new(result.Status, result.Entity is null ? null : mapper.Map<MovieDTO>(result.Entity));
    }

    public async Task<MetadataWriteResult<MovieDTO>> ChangeMovieLifecycle(long id, MetadataLifecycleAction action, CancellationToken token)
    {
        var result = await movies.ChangeLifecycleAsync(id, action, token);
        return new(result.Status, result.Entity is null ? null : mapper.Map<MovieDTO>(result.Entity), result.Changed);
    }

    private static Expression<Func<MovieDetails, bool>> GetFilterExpressionTree(MoviesRequestFilter filter)
    {
        Expression<Func<MovieDetails, bool>> condition = movie => true;

        if (filter.MinRating is int minRating)
            condition = condition.And(movie => movie.Rating >= minRating);
        if (filter.MaxRating is int maxRating)
            condition = condition.And(movie => movie.Rating <= maxRating);
        if (filter.MinYear is int minYear)
            condition = condition.And(movie => movie.Year >= minYear);
        if (filter.MaxYear is int maxYear)
            condition = condition.And(movie => movie.Year <= maxYear);
        if (filter.MinLength is int minLength)
            condition = condition.And(movie => movie.Runtime >= minLength);
        if (filter.MaxLength is int maxLength)
            condition = condition.And(movie => movie.Runtime <= maxLength);
        if (!string.IsNullOrWhiteSpace(filter.Title))
        {
            var title = filter.Title;
            condition = condition.And(movie => movie.Title.ToUpper().Contains(title) ||
                movie.EnglishTitle.ToUpper().Contains(title));
        }

        if (filter.Languages is { Length: > 0 } languages && !languages.Contains(nameof(MovieLanguage.All)))
        {
            Expression<Func<MovieDetails, bool>> any = movie => false;
            foreach (var language in languages)
            {
                var code = language.ToLowerInvariant();
                any = any.Or(movie => movie.Language.ToLower() == code);
            }
            condition = condition.And(any);
        }

        // Genres are stored as CSV; match complete delimited tokens rather than substrings.
        if (filter.Genres is { Length: > 0 } genres && !genres.Contains(nameof(MovieGenre.All)))
        {
            Expression<Func<MovieDetails, bool>> any = movie => false;
            foreach (var genre in genres)
            {
                var token = "," + genre.Replace(" ", "").ToUpperInvariant() + ",";
                any = any.Or(movie => movie.Genres != null &&
                    ("," + movie.Genres.Replace(" ", "").ToUpper() + ",").Contains(token));
            }
            condition = condition.And(any);
        }

        return condition;
    }

    private static Expression<Func<MovieDetails, object>>[] GetKeySelectors(SortingFilter sorting) =>
        (sorting.Fields ?? []).Select<string, Expression<Func<MovieDetails, object>>>(field => field switch
        {
            nameof(MovieSortingFields.CreatedAt) => movie => movie.CreatedAt,
            nameof(MovieSortingFields.Id) => movie => movie.Id,
            nameof(MovieSortingFields.Language) => movie => movie.Language,
            nameof(MovieSortingFields.Rating) => movie => movie.Rating,
            nameof(MovieSortingFields.Runtime) => movie => movie.Runtime,
            nameof(MovieSortingFields.Title) => movie => movie.Title,
            nameof(MovieSortingFields.Year) => movie => movie.Year,
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        }).ToArray();
}
