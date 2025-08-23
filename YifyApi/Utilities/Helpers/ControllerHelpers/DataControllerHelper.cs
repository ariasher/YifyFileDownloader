using YifyApi.Models.Transit.Request;
using YifyCommon.Models.DataModels;
using YifyCommon.Services.Contracts;
using YifyCommon.Models.Constants;
using YifyApi.Models.DTOs;
using AutoMapper;
using YifyApi.Models.Filters;
using System.Collections.Generic;
using System.Linq.Expressions;
using System;
using YifyCommon.Extensions;
using System.Linq;
using YifyApi.Models.Constants;

namespace YifyApi.Utilities.Helpers.ControllerHelpers
{
    public class DataControllerHelper
    {
        private readonly IMovieDetailsService _movieDetailsService;
        private readonly ITorrentDetailsService _torrentDetailsService;
        private readonly IMapper _mapper;

        public DataControllerHelper(IMovieDetailsService movieDetailsService, ITorrentDetailsService torrentDetailsService, IMapper mapper)
        {
            _movieDetailsService = movieDetailsService;
            _torrentDetailsService = torrentDetailsService;
            _mapper = mapper;
        }

        public async Task<IEnumerable<MovieDTO>> GetMovies(BaseRequestDTO requestDTO)
        {
            var movies = await _movieDetailsService.GetAllActiveAsync(requestDTO.Limit, requestDTO.Page, DataOrder.Ascending);
            var moviesDto = _mapper.Map<IEnumerable<MovieDTO>>(movies);

            return moviesDto;
        }

        public async Task<IEnumerable<MovieDTO>> GetMovies(BaseRequestDTO requestDTO, MoviesRequestFilter filter)
        {
            Expression<Func<MovieDetails, bool>> condition = GetFilterExpressionTree(filter);
            Expression<Func<MovieDetails, object>>[] keySelectors = GetKeySelectors(filter.SortingFilter!);
            DataOrder order = Enum.Parse<DataOrder>(filter.SortingFilter!.DataOrder!);

            var movies = await _movieDetailsService.GetAllActiveAsync(requestDTO.Limit, requestDTO.Page, condition, order, keySelectors);
            var moviesDto = _mapper.Map<IEnumerable<MovieDTO>>(movies);

            return moviesDto;
        }

        private Expression<Func<MovieDetails, bool>> GetFilterExpressionTree(MoviesRequestFilter filter)
        {
            Expression<Func<MovieDetails, bool>> condition = (movie) => true;

            if (filter.MinRating.HasValue)
            {
                condition = condition.And(movie => movie.Rating >= filter.MinRating!.Value);
                condition = condition.And(movie => movie.Rating <= filter.MaxRating!.Value);
            }

            if (filter.MinYear.HasValue)
            {
                condition = condition.And(movie => movie.Year >= filter.MinYear!.Value);
                condition = condition.And(movie => movie.Year <= filter.MaxYear!.Value);
            }

            if (filter.MinLength.HasValue)
            {
                condition = condition.And(movie => movie.Runtime >= filter.MinLength!.Value);
                condition = condition.And(movie => movie.Runtime <= filter.MaxLength!.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.Title))
            {
                condition = condition.And(movie => movie.Title.ToUpper().Contains(filter.Title) || movie.EnglishTitle.ToUpper().Contains(filter.Title));
            }

            if (filter.Languages != null
                && !filter.Languages.Contains(MovieLanguage.All.Name()))
            {
                condition = condition.And(movie => filter.Languages.Any(lang => movie.Language.Contains(lang)));
            }

            if (filter.Genres != null
                && !filter.Genres.Contains(MovieGenre.All.Name()))
            {
                condition = condition.And(movie => !string.IsNullOrWhiteSpace(movie.Genres) 
                && filter.Genres.Any(genre => movie.Genres.Contains(genre)));
            }

            return condition;
        }

        private Expression<Func<MovieDetails, object>>[] GetKeySelectors(SortingFilter sortingFilter)
        {
            Expression<Func<MovieDetails, object>>[] keySelectors = new Expression<Func<MovieDetails, object>>[sortingFilter.Fields!.Length];

            for (int i = 0; i < keySelectors.Length; ++i)
            {
                keySelectors[i] = sortingFilter.Fields![i] switch
                {
                    nameof(MovieSortingFields.CreatedAt) => (movie) => movie.CreatedAt,
                    nameof(MovieSortingFields.Id) => (movie) => movie.Id,
                    nameof(MovieSortingFields.Language) => (movie) => movie.Language,
                    nameof(MovieSortingFields.Rating) => (movie) => movie.Rating,
                    nameof(MovieSortingFields.Runtime) => (movie) => movie.Runtime,
                    nameof(MovieSortingFields.Title) => (movie) => movie.Title,
                    nameof(MovieSortingFields.Year) => (movie) => movie.Year,
                };
            }

            return keySelectors;
        }
    }
}
