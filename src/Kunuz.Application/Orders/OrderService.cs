using FluentValidation;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Orders;

public sealed class OrderService(IKunuzDbContext db, IValidator<CreateOrderRequest> validator, TimeProvider clock,
    IOrderNotifier notifier)
{
    public async Task<CreateOrderResult> CreateAsync(
        CreateOrderRequest request, string? idempotencyKey, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        if (idempotencyKey is not null && await FindReplayAsync(idempotencyKey, request, ct) is { } earlier)
            return earlier;

        var customer = request.Customer!;
        var order = Order.Create(customer.Name!, customer.Phone!, customer.Governorate!, customer.Address!,
            customer.Notes, await BuildItemsAsync(request.Items!, ct), idempotencyKey, clock.GetUtcNow().UtcDateTime);

        db.Orders.Add(order);
        try
        {
            // One SaveChanges is one transaction: the order and its items commit together or not at all.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (idempotencyKey is not null && db.IsDuplicateIdempotencyKey(e))
        {
            // A concurrent request with the same key committed first; answer with its order.
            if (await FindReplayAsync(idempotencyKey, request, ct) is { } winner) return winner;
            throw;
        }

        // Only reached when this request created the order; replays return above.
        var created = OrderDto.From(order);
        notifier.OrderCreated(created);
        return new CreateOrderResult(created, Replayed: false);
    }

    private async Task<List<OrderItem>> BuildItemsAsync(IReadOnlyList<OrderItemRequest?> lines, CancellationToken ct)
    {
        // Distinct: two variants of one product are two lines but a single product to look up.
        var ids = lines.Select(l => l!.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        return [.. lines.Select(line => products.TryGetValue(line!.ProductId!.Value, out var product)
            ? OrderItem.FromProduct(product, line.Qty!.Value, line.VariantChoice)
            : throw new DomainException("PRODUCT_NOT_FOUND", $"Product {line.ProductId} is not available."))];
    }

    private async Task<CreateOrderResult?> FindReplayAsync(string key, CreateOrderRequest request, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.IdempotencyKey == key, ct);
        if (order is null) return null;

        // Never hand one customer's order to another, or silently drop a different cart, over a reused key.
        if (!IsSameOrder(order, request))
            throw new ConflictException("IDEMPOTENCY_KEY_REUSED",
                "This Idempotency-Key was already used for a different order.");

        return new CreateOrderResult(OrderDto.From(order), Replayed: true);
    }

    private static bool IsSameOrder(Order order, CreateOrderRequest request)
    {
        var saved = order.Items.Select(i => (i.ProductId, i.Qty, Choice: i.VariantChoice ?? ""));
        var sent = request.Items!.Select(i =>
            (ProductId: i!.ProductId!.Value, Qty: i.Qty!.Value, Choice: i.VariantChoice?.Trim() ?? ""));

        return order.CustomerPhone == request.Customer!.Phone!.Trim() && saved.Order().SequenceEqual(sent.Order());
    }
}
