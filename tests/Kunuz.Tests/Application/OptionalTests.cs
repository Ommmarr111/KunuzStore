using System.Text.Json;
using Kunuz.Application.Admin;

namespace Kunuz.Tests.Application;

public class OptionalTests
{
    private static UpdateProductRequest Parse(string json)
        => JsonSerializer.Deserialize<UpdateProductRequest>(json, JsonSerializerOptions.Web)!;

    [Fact]
    public void Omitted_null_and_set_are_three_different_things()
    {
        Assert.False(Parse("{}").OldPrice.HasValue);
        Assert.Equal(80m, Parse("{}").OldPrice.Or(80m));

        Assert.True(Parse("""{"oldPrice":null}""").OldPrice.HasValue);
        Assert.Null(Parse("""{"oldPrice":null}""").OldPrice.Or(80m));

        Assert.Equal(120m, Parse("""{"oldPrice":120}""").OldPrice.Or(80m));
    }

    [Theory]
    [InlineData("""{"price":null}""")]
    [InlineData("""{"inStock":null}""")]
    [InlineData("""{"categoryId":null}""")]
    [InlineData("""{"price":"abc"}""")]
    public void Null_is_refused_where_it_has_no_meaning(string json)
        => Assert.Throws<JsonException>(() => Parse(json));
}
