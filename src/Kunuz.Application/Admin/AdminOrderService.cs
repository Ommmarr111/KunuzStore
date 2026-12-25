using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Application.Common.Models;
using Kunuz.Application.Orders;
using Kunuz.Domain.Common;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;
using Kunuz.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Admin;

public sealed record UpdateOrderStatusRequest(string? Status);

public sealed record StatsDto(int ProductCount, int OrderCount, int NewOrderCount, decimal Revenue);

public sealed class AdminOrderService(IKunuzDbContext db)
{
    public async Task<PagedResult<OrderDto>> ListAsync(OrderFilter filter, PageRequest page, CancellationToken ct)
    {
        var query = db.Orders.AsNoTracking();
        if (filter.Status is { } status) query = query.Where(o => o.Status == status);
        if (filter.From is { } from) query = query.Where(o => o.CreatedAt >= from);
        if (filter.Before is { } before) query = query.Where(o => o.CreatedAt < before);

        var total = await query.CountAsync(ct);
        var orders = await query
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip(page.Skip).Take(page.Limit)
            .Include(o => o.Items)
            .ToListAsync(ct);

        return new PagedResult<OrderDto>([.. orders.Select(OrderDto.From)], total, page.Page, page.Limit);
    }

    public async Task<OrderDto> GetAsync(string? id, CancellationToken ct)
        => OrderDto.From(await FindAsync(db.Orders.AsNoTracking(), id, ct));

    public async Task<OrderDto> ChangeStatusAsync(string? id, UpdateOrderStatusRequest request, CancellationToken ct)
    {
        if (!OrderStatusKey.TryParse(request.Status, out var next))
            throw new DomainException("VALIDATION_ERROR", $"status must be one of: {OrderStatusKey.All}.");

        var order = await FindAsync(db.Orders, id, ct);
        order.ChangeStatus(next);
        // RowVersion makes a simultaneous change fail here, which the exception handler reports as 409.
        await db.SaveChangesAsync(ct);
        return OrderDto.From(order);
    }

    /// <summary>Every figure is computed by SQL Server; no orders are loaded.</summary>
    public async Task<StatsDto> GetStatsAsync(CancellationToken ct) => new(
        ProductCount: await db.Products.CountAsync(ct),   // the query filter excludes deleted products
        OrderCount: await db.Orders.CountAsync(ct),
        NewOrderCount: await db.Orders.CountAsync(o => o.Status == OrderStatus.New, ct),
        Revenue: await db.Orders.Where(o => o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total, ct) ?? 0m);

    /// <summary>A malformed number is simply an order that does not exist: 404, never 400 or 500.</summary>
    private static async Task<Order> FindAsync(IQueryable<Order> orders, string? id, CancellationToken ct)
        => (OrderNumber.TryParse(id, out var key)
                ? await orders.Include(o => o.Items).SingleOrDefaultAsync(o => o.Id == key, ct)
                : null)
            ?? throw new NotFoundException("Order was not found.");
}
