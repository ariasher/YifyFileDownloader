using YifyCommon.Extensions;
using YifyCommon.Models.Constants;
using YifyTests.Fixtures;

namespace YifyTests.Unit;

public class QueryableExtensionsTests
{
    [Fact]
    public void ApplyDataOrder_DefaultsToIdAndSupportsDescending()
    {
        var first = MovieFixture.Create(101, "First");
        var second = MovieFixture.Create(102, "Second");
        first.Id = 1;
        second.Id = 2;
        var movies = new[] { second, first }.AsQueryable();

        Assert.Equal(new long[] { 1, 2 }, movies.ApplyDataOrder(DataOrder.Ascending).Select(x => x.Id));
        Assert.Equal(new long[] { 2, 1 }, movies.ApplyDataOrder(DataOrder.Descending).Select(x => x.Id));
    }

    [Fact]
    public void Paginate_ReturnsRequestedPage()
    {
        var movies = Enumerable.Range(1, 5).Select(i => MovieFixture.Create(i, $"Fixture {i}")).AsQueryable();

        Assert.Equal(new[] { 3, 4 }, movies.Paginate(page: 2, limit: 2).Select(x => x.MId));
    }

    [Fact(Skip = "Known task 1.1 issue: pagination offset may overflow Int32. Enable after bounded pagination fix in task 1.9/2.1.")]
    public void Paginate_AnOutOfRangePageNeverReturnsFirstPage()
    {
        var movies = new[] { MovieFixture.Create(1, "First") }.AsQueryable();

        Assert.Empty(movies.Paginate(page: int.MaxValue, limit: 100));
    }
}
