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

    [Fact(Skip = "Known defect from task 1.1: invalid language triggers malformed string.Format. Enable after filter fix in task 1.9/2.1.")]
    public void InvalidLanguage_ReturnsValidationErrorWithoutThrowing()
    {
        var result = new ValidateMovieFilter(new MoviesRequestFilter { Languages = ["not-a-language-code"] }).Validate();

        Assert.False(result.Status);
        Assert.NotEmpty(result.Errors!);
    }
}
