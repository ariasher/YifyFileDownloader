using AutoMapper;
using YifyApi.Models.DTOs;
using YifyCommon.Models.DataModels;
using System.Globalization;

namespace YifyApi.Profiles;

public class MovieDetailsProfile : Profile
{
    public MovieDetailsProfile()
    {
        CreateMap<MovieDetails, MovieDTO>()
            .ForMember(dest => dest.MovieId, opt => opt.MapFrom(src => src.MId))
            .ForMember(dest => dest.CreatedAt, opt => opt.MapFrom(src => src.CreatedAt.ToString("O", CultureInfo.InvariantCulture)))
            .ForMember(dest => dest.UpdatedAt, opt => opt.MapFrom(src => src.UpdatedAt.ToString("O", CultureInfo.InvariantCulture)))
            .ForMember(dest => dest.DeletedAt, opt => opt.MapFrom(src => src.DeletedAt.HasValue
                ? src.DeletedAt.Value.ToString("O", CultureInfo.InvariantCulture) : null));

        CreateMap<MovieDetails, MovieWithTorrentDTO>()
            .IncludeBase<MovieDetails, MovieDTO>();
    }
}
