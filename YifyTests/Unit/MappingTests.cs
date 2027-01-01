using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using YifyApi.Models.DTOs;
using YifyApi.Profiles;
using YifyTests.Fixtures;

namespace YifyTests.Unit;

public class MappingTests
{
    private static IMapper CreateMapper()
        => new MapperConfiguration(configuration =>
            configuration.AddMaps(typeof(MovieDetailsProfile).Assembly),
            NullLoggerFactory.Instance).CreateMapper();

    [Fact]
    public void MovieProfile_MapsCommonMetadata()
    {
        var movie = MovieFixture.Create(101, "Synthetic movie");
        movie.Id = 12;
        var dto = CreateMapper().Map<MovieDTO>(movie);

        Assert.Equal(movie.Id, dto.Id);
        Assert.Equal(movie.Title, dto.Title);
        Assert.Equal(movie.ImdbCode, dto.ImdbCode);
        Assert.Equal(movie.Rating, dto.Rating);
        Assert.Equal(movie.Runtime, dto.Runtime);
        Assert.False(string.IsNullOrWhiteSpace(dto.CreatedAt));
    }

    [Fact]
    public void MovieWithTorrentProfile_MapsAssociatedMetadata()
    {
        var movie = MovieFixture.Create(101, "Synthetic movie");
        var torrent = MovieFixture.AttachTorrent(movie);

        var dto = CreateMapper().Map<MovieWithTorrentDTO>(movie);

        var mapped = Assert.Single(dto.Torrents);
        Assert.Equal(torrent.Hash, mapped.Hash);
        Assert.Equal(torrent.Quality, mapped.Quality);
        Assert.Equal(torrent.URL, mapped.URL);
    }

    [Fact]
    public void MovieProfile_MapsExternalMovieId()
    {
        var movie = MovieFixture.Create(101, "Synthetic movie");

        Assert.Equal(movie.MId, CreateMapper().Map<MovieDTO>(movie).MovieId);
    }
    [Fact]
    public void MappingProfiles_ValidateAndPreserveAuditMetadata()
    {
        var mapper = CreateMapper();
        mapper.ConfigurationProvider.AssertConfigurationIsValid();
        var movie = MovieFixture.Create(101, "Movie");
        movie.DeletedAt = movie.CreatedAt;
        var detail = mapper.Map<MovieWithTorrentDTO>(movie);

        Assert.Equal(101, detail.MovieId);
        Assert.Equal("2025-01-01T12:00:00.0000000Z", detail.CreatedAt);
        Assert.Equal(detail.CreatedAt, detail.DeletedAt);
        Assert.Equal(movie.IsActive, detail.IsActive);
    }
}
