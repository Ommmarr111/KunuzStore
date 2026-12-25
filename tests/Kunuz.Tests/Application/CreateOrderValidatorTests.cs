using Kunuz.Application.Orders;

namespace Kunuz.Tests.Application;

public class CreateOrderValidatorTests
{
    private static readonly CustomerRequest Customer = new("أحمد", "01012345678", "القاهرة", "شارع التحرير", null);
    private static readonly OrderItemRequest Item = new(Guid.NewGuid(), 1, null);

    [Fact]
    public void Accepts_a_valid_request() => AssertError(null, new(Customer, [Item]));

    [Fact]
    public void Rejects_missing_parts_with_a_clear_message()
    {
        AssertError("customer is required", new(null, [Item]));
        AssertError("customer.name", new(Customer with { Name = " " }, [Item]));
        AssertError("customer.phone", new(Customer with { Phone = null }, [Item]));
        AssertError("customer.phone", new(Customer with { Phone = "01312345678" }, [Item]));
        AssertError("customer.governorate", new(Customer with { Governorate = null }, [Item]));
        AssertError("customer.address", new(Customer with { Address = new string('x', 301) }, [Item]));
        AssertError("customer.notes", new(Customer with { Notes = new string('x', 501) }, [Item]));
        AssertError("at least one", new(Customer, null));
        AssertError("at least one", new(Customer, []));
        AssertError("at most 50", new(Customer, [.. Enumerable.Repeat(Item, 51)]));
        AssertError("null", new(Customer, [null]));
        AssertError("productId", new(Customer, [Item with { ProductId = null }]));
        AssertError("productId", new(Customer, [Item with { ProductId = Guid.Empty }]));
        AssertError("qty", new(Customer, [Item with { Qty = null }]));
        AssertError("qty", new(Customer, [Item with { Qty = 0 }]));
        AssertError("qty", new(Customer, [Item with { Qty = 100 }]));
    }

    private static void AssertError(string? expected, CreateOrderRequest request)
    {
        var result = new CreateOrderValidator().Validate(request);
        if (expected is null) Assert.True(result.IsValid);
        else Assert.Contains(expected, result.Errors.First().ErrorMessage);
    }
}
