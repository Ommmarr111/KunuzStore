using System.Text.RegularExpressions;
using Kunuz.Domain.Common;
using Kunuz.Domain.Enums;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Domain.Entities;

public partial class Order
{
    public const int CustomerNameMaxLength = 100;
    public const int CustomerPhoneMaxLength = 15;
    public const int GovernorateMaxLength = 40;
    public const int AddressMaxLength = 300;
    public const int NotesMaxLength = 500;
    public const int IdempotencyKeyMaxLength = 100;

    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.New] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.Delivered, OrderStatus.Cancelled],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = [],
    };

    private readonly List<OrderItem> _items = [];

    /// <summary>Assigned by the OrderNumbers sequence on insert; see <see cref="OrderNumber"/>.</summary>
    public int Id { get; private set; }

    public string CustomerName { get; private set; } = default!;
    public string CustomerPhone { get; private set; } = default!;
    public string Governorate { get; private set; } = default!;
    public string Address { get; private set; } = default!;
    public string? Notes { get; private set; }
    public decimal Total { get; private set; }
    public OrderStatus Status { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = default!;

    public IReadOnlyCollection<OrderItem> Items => _items;

    private Order() { }   // EF Core

    public static Order Create(string customerName, string customerPhone, string governorate, string address,
        string? notes, IEnumerable<OrderItem> items, string? idempotencyKey, DateTime createdAtUtc)
    {
        customerPhone = customerPhone?.Trim() ?? string.Empty;
        if (!IsValidPhone(customerPhone))
            throw Guard.Invalid("customer.phone must be a valid Egyptian mobile number, e.g. 01012345678.");

        var order = new Order
        {
            CustomerName = Guard.Required(customerName, CustomerNameMaxLength, "customer.name"),
            CustomerPhone = customerPhone,
            Governorate = Guard.Required(governorate, GovernorateMaxLength, "customer.governorate"),
            Address = Guard.Required(address, AddressMaxLength, "customer.address"),
            Notes = Guard.Optional(notes, NotesMaxLength, "customer.notes"),
            IdempotencyKey = Guard.Optional(idempotencyKey, IdempotencyKeyMaxLength, "Idempotency-Key"),
            Status = OrderStatus.New,
            CreatedAt = createdAtUtc,
        };

        order._items.AddRange(items);
        if (order._items.Count == 0) throw Guard.Invalid("An order needs at least one item.");
        order.Total = order._items.Sum(i => i.Price * i.Qty);
        return order;
    }

    public static bool IsValidPhone(string? phone) => phone is not null && EgyptianMobile().IsMatch(phone);

    public void ChangeStatus(OrderStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new InvalidStatusTransitionException(
                $"An order cannot move from '{Status.ToString().ToLowerInvariant()}' to '{next.ToString().ToLowerInvariant()}'.");
        Status = next;
    }

    // \z rather than $, which would also accept a trailing newline.
    [GeneratedRegex(@"^01[0125][0-9]{8}\z")]
    private static partial Regex EgyptianMobile();
}
