using Kunuz.Domain.Common;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;

namespace Kunuz.Application.Orders;

// Deliberately has no name, price, total or variantLabel: anything extra a client sends is ignored.
public sealed record CreateOrderRequest(CustomerRequest? Customer, IReadOnlyList<OrderItemRequest?>? Items);

public sealed record CustomerRequest(string? Name, string? Phone, string? Governorate, string? Address, string? Notes);

public sealed record OrderItemRequest(Guid? ProductId, int? Qty, string? VariantChoice);

public sealed record CustomerDto(string Name, string Phone, string Governorate, string Address, string? Notes);

public sealed record OrderItemDto(Guid ProductId, string Name, decimal Price, int Qty,
    string? VariantLabel, string? VariantChoice);

public sealed record OrderDto(string Id, CustomerDto Customer, IReadOnlyList<OrderItemDto> Items,
    decimal Total, OrderStatus Status, DateTime CreatedAt)
{
    public static OrderDto From(Order o) => new(
        OrderNumber.Format(o.Id),
        new CustomerDto(o.CustomerName, o.CustomerPhone, o.Governorate, o.Address, o.Notes),
        [.. o.Items.Select(i => new OrderItemDto(i.ProductId, i.Name, i.Price, i.Qty, i.VariantLabel, i.VariantChoice))],
        o.Total, o.Status, o.CreatedAt);
}

/// <param name="Replayed">True when an earlier order with the same idempotency key was returned.</param>
public sealed record CreateOrderResult(OrderDto Order, bool Replayed);
