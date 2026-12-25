using Kunuz.Domain.Common;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Tests.Domain;

public class OrderTests
{
    [Fact]
    public void Create_snapshots_the_product_and_computes_the_total()
    {
        var rug = TestData.Product(price: 2100.50m, variants: [ProductVariant.Create("المقاس", ["صغير", "كبير"])]);
        var lamp = TestData.Product(price: 100m);

        var order = TestData.Order(OrderItem.FromProduct(rug, 2, "كبير"), OrderItem.FromProduct(lamp, 1, null));
        rug.ChangePrice(9999m, null);

        Assert.Equal(4301m, order.Total);
        Assert.Equal(OrderStatus.New, order.Status);
        var line = order.Items.First();
        Assert.Equal((2100.50m, "المقاس", "كبير"), (line.Price, line.VariantLabel, line.VariantChoice));
    }

    [Fact]
    public void Create_rejects_an_empty_order()
        => Assert.Throws<DomainException>(() => TestData.Order());

    [Theory]
    [InlineData("01312345678")]
    [InlineData("0101234567")]
    [InlineData("010123456789")]
    [InlineData("+201012345678")]
    [InlineData("٠١٠١٢٣٤٥٦٧٨")]
    [InlineData("")]
    public void Create_rejects_invalid_phones(string phone)
        => Assert.Throws<DomainException>(() => TestData.Order(phone, OrderItem.FromProduct(TestData.Product(), 1, null)));

    [Fact]
    public void Items_reject_unavailable_products_and_bad_quantities()
    {
        var deleted = TestData.Product();
        deleted.Delete();

        AssertCode("PRODUCT_NOT_FOUND", () => OrderItem.FromProduct(deleted, 1, null));
        AssertCode("OUT_OF_STOCK", () => OrderItem.FromProduct(TestData.Product(inStock: false), 1, null));
        AssertCode("VALIDATION_ERROR", () => OrderItem.FromProduct(TestData.Product(), 0, null));
    }

    [Fact]
    public void Items_require_a_valid_choice_exactly_when_the_product_has_variants()
    {
        var rug = TestData.Product(variants: [ProductVariant.Create("المقاس", ["صغير"])]);

        AssertCode("INVALID_VARIANT", () => OrderItem.FromProduct(rug, 1, null));
        AssertCode("INVALID_VARIANT", () => OrderItem.FromProduct(rug, 1, "ضخم"));
        AssertCode("INVALID_VARIANT", () => OrderItem.FromProduct(TestData.Product(), 1, "صغير"));
    }

    [Fact]
    public void Status_allows_only_the_documented_transitions()
    {
        OrderStatus[] path = [OrderStatus.New, OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered];

        for (var i = 0; i < path.Length; i++)
        {
            foreach (var next in Enum.GetValues<OrderStatus>())
            {
                var order = At(path[..(i + 1)]);
                var allowed = (i + 1 < path.Length && next == path[i + 1])
                    || (next == OrderStatus.Cancelled && path[i] != OrderStatus.Delivered);

                if (allowed)
                {
                    order.ChangeStatus(next);
                    Assert.Equal(next, order.Status);
                }
                else
                {
                    Assert.Throws<InvalidStatusTransitionException>(() => order.ChangeStatus(next));
                    Assert.Equal(path[i], order.Status);
                }
            }
        }

        foreach (var next in Enum.GetValues<OrderStatus>())
            Assert.Throws<InvalidStatusTransitionException>(
                () => At([OrderStatus.New, OrderStatus.Cancelled]).ChangeStatus(next));
    }

    [Theory]
    [InlineData("KZ-1001", 1001)]
    [InlineData("kz-1001", 1001)]
    [InlineData("Kz-2147483647", int.MaxValue)]
    public void OrderNumber_parses_valid_ids(string value, int expected)
    {
        Assert.True(OrderNumber.TryParse(value, out var id));
        Assert.Equal(expected, id);
        Assert.Equal(value.ToUpperInvariant(), OrderNumber.Format(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1001")]
    [InlineData("KZ-")]
    [InlineData("KZ-abc")]
    [InlineData("KZ--1")]
    [InlineData("KZ- 1001")]
    [InlineData("KZ-1001 ")]
    [InlineData("KZ-01001")]
    [InlineData("KZ-99999999999")]
    public void OrderNumber_rejects_malformed_ids(string? value)
        => Assert.False(OrderNumber.TryParse(value, out _));

    private static Order At(OrderStatus[] path)
    {
        var order = TestData.Order(OrderItem.FromProduct(TestData.Product(), 1, null));
        foreach (var status in path.Skip(1)) order.ChangeStatus(status);
        return order;
    }

    private static void AssertCode(string code, Action action)
        => Assert.Equal(code, Assert.Throws<DomainException>(action).Code);
}
