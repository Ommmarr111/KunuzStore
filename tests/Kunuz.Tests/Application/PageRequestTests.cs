using Kunuz.Application.Common.Models;

namespace Kunuz.Tests.Application;

public class PageRequestTests
{
    [Theory]
    [InlineData(null, null, 1, 20)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, -5, 1, 1)]
    [InlineData(3, 50, 3, 50)]
    [InlineData(1, 1000, 1, 50)]
    public void Clamps_page_and_limit(int? page, int? limit, int expectedPage, int expectedLimit)
    {
        var request = new PageRequest(page, limit);
        Assert.Equal((expectedPage, expectedLimit), (request.Page, request.Limit));
    }

    [Fact]
    public void Huge_pages_never_overflow_the_offset()
        => Assert.True(new PageRequest(int.MaxValue, 50).Skip > 0);
}
