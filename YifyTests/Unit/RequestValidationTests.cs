using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
using YifyApi.Validations;
using YifyCommon.Models.Constants;

namespace YifyTests.Unit;

public class RequestValidationTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 2)]
    [InlineData(100, 1)]
    public void ValidPagination_IsAccepted(int limit, int page)
    {
        var result = new ValidateBaseRequestDto().Validate(new BaseRequestDTO { Limit = limit, Page = page });

        Assert.True(result.Status);
        Assert.Empty(result.Errors!);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(101, 1)]
    [InlineData(10, 0)]
    [InlineData(10, -1)]
    public void InvalidPagination_IsRejected(int limit, int page)
    {
        var result = new ValidateBaseRequestDto().Validate(new BaseRequestDTO { Limit = limit, Page = page });

        Assert.False(result.Status);
        Assert.NotEmpty(result.Errors!);
    }

    [Fact]
    public void ValidFilter_AppliesDefaultsAndNormalizesTitle()
    {
        var filter = new MoviesRequestFilter { MinRating = 7, Title = "  fixture title  " };
        var validator = new ValidateMovieFilter(filter);

        Assert.True(validator.Validate().Status);
        validator.CleanUp();

        Assert.Equal(7, filter.MinRating);
        Assert.Equal(10, filter.MaxRating);
        Assert.Equal("FIXTURE TITLE", filter.Title);
        Assert.Equal(nameof(DataOrder.Ascending), filter.SortingFilter!.DataOrder);
        Assert.Equal(new[] { "Id" }, filter.SortingFilter.Fields);
    }

    [Fact]
    public void ReversedRatingRange_IsRejected()
    {
        var result = new ValidateMovieFilter(new MoviesRequestFilter { MinRating = 9, MaxRating = 6 }).Validate();

        Assert.False(result.Status);
        Assert.NotEmpty(result.Errors!);
    }

    [Fact]
    public void InvalidLanguage_ReturnsValidationErrorWithoutThrowing()
    {
        var result = new ValidateMovieFilter(new MoviesRequestFilter { Languages = ["not-a-language-code"] }).Validate();

        Assert.False(result.Status);
        Assert.NotEmpty(result.Errors!);
    }
    [Theory]
    [InlineData(11, null)]
    [InlineData(null, 4)]
    public void OneSidedRatingOutsideBounds_IsRejected(int? min, int? max)
    {
        var validator = new ValidateMovieFilter(new MoviesRequestFilter { MinRating = min, MaxRating = max });
        Assert.False(validator.Validate().Status);
    }

    [Fact]
    public void InvalidGenreAndSorting_ReturnStructuredErrors()
    {
        var filter = new MoviesRequestFilter
        {
            Genres = ["invalid"], SortingFilter = new SortingFilter { Fields = ["invalid"], DataOrder = "invalid" }
        };
        var result = new ValidateMovieFilter(filter).Validate();
        Assert.False(result.Status);
        Assert.Equal(3, result.Errors!.Count);
    }

    [Fact]
    public void RequestDefaultsAndEmptyArrays_AreUsable()
    {
        var request = new BaseRequestDTO();
        Assert.Equal(10, request.Limit);
        Assert.Equal(1, request.Page);
        var filter = new MoviesRequestFilter { Genres = [], Languages = [], SortingFilter = new SortingFilter { Fields = [] } };
        var validator = new ValidateMovieFilter(filter);
        Assert.True(validator.Validate().Status);
        validator.CleanUp();
        Assert.Null(filter.Genres);
        Assert.Null(filter.Languages);
        Assert.Equal(new[] { "Id" }, filter.SortingFilter!.Fields);
    }
}
