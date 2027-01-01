using AutoMapper;
using YifyApi.Models.DTOs;
using YifyCommon.Models.DataModels;
using System.Globalization;

namespace YifyApi.Profiles;

public class TorrentDetailsProfile : Profile
{
    public TorrentDetailsProfile()
    {
        CreateMap<TorrentDetails, TorrentDTO>()
            .ForMember(dest => dest.CreatedAt, opt => opt.MapFrom(src => src.CreatedAt.ToString("O", CultureInfo.InvariantCulture)))
            .ForMember(dest => dest.UpdatedAt, opt => opt.MapFrom(src => src.UpdatedAt.ToString("O", CultureInfo.InvariantCulture)))
            .ForMember(dest => dest.DeletedAt, opt => opt.MapFrom(src => src.DeletedAt.HasValue
                ? src.DeletedAt.Value.ToString("O", CultureInfo.InvariantCulture) : null));
    }
}
