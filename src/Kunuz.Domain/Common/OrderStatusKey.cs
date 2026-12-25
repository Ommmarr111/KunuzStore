using Kunuz.Domain.Enums;

namespace Kunuz.Domain.Common;

/// <summary>The lowercase status keys used by the API and the database, e.g. "new".</summary>
public static class OrderStatusKey
{
    private static readonly Dictionary<string, OrderStatus> ByKey =
        Enum.GetValues<OrderStatus>().ToDictionary(ToKey, StringComparer.OrdinalIgnoreCase);

    public static string All { get; } = string.Join(", ", Enum.GetValues<OrderStatus>().Select(ToKey));

    public static string ToKey(OrderStatus status) => status.ToString().ToLowerInvariant();

    // Not Enum.TryParse, which would also accept "3" and "new,shipped".
    public static bool TryParse(string? key, out OrderStatus status) => ByKey.TryGetValue(key ?? "", out status);
}
