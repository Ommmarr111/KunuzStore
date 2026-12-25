using Kunuz.Domain.Entities;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Tests.Domain;

public class CatalogTests
{
    [Theory]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("10.005", null)]
    [InlineData("100", "100")]
    [InlineData("100", "90")]
    public void Product_rejects_invalid_prices(string price, string? oldPrice)
    {
        var product = TestData.Product(price: 50m);

        Assert.Throws<DomainException>(() => product.ChangePrice(
            decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture),
            oldPrice is null ? null : decimal.Parse(oldPrice, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(50m, product.Price);
    }

    [Theory]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/images/a.png")]
    [InlineData("javascript:alert(1)")]
    public void Product_accepts_only_hosted_image_urls(string url)
        => Assert.Throws<DomainException>(() => TestData.Product().ReplaceImages([url]));

    [Fact]
    public void Product_allows_one_variant_group_with_unique_options()
    {
        var size = ProductVariant.Create("المقاس", ["صغير"]);

        Assert.Throws<DomainException>(() => TestData.Product(variants: [size, ProductVariant.Create("اللون", ["بني"])]));
        Assert.Throws<DomainException>(() => ProductVariant.Create("المقاس", []));
        Assert.Throws<DomainException>(() => ProductVariant.Create("المقاس", ["صغير", " صغير "]));
    }

    [Fact]
    public void Only_a_deleted_product_can_lose_its_category()
    {
        var product = TestData.Product();
        Assert.Throws<DomainException>(product.DetachFromCategory);

        product.Delete();
        product.DetachFromCategory();
        Assert.Null(product.CategoryId);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#FFF")]
    [InlineData("#GGGGGG")]
    public void Category_requires_a_hex_color(string color)
        => Assert.Throws<DomainException>(() => Category.Create("سجاد", "LayoutGrid", color));
}
