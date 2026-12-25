using System.Globalization;
using Kunuz.Domain.Common;
using Kunuz.Domain.Enums;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Application.Admin;

/// <summary>Validated order filters. The date range is half-open: From &lt;= CreatedAt &lt; Before, in UTC.</summary>
public sealed record OrderFilter(OrderStatus? Status, DateTime? From, DateTime? Before)
{
    private static readonly string[] TimestampFormats =
        ["yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];

    public static OrderFilter Parse(string? status, string? from, string? to)
    {
        OrderStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
            parsedStatus = OrderStatusKey.TryParse(status.Trim(), out var value)
                ? value
                : throw Invalid($"status must be one of: {OrderStatusKey.All}.");

        var start = ParseBound(from, "from", inclusiveEnd: false);
        var before = ParseBound(to, "to", inclusiveEnd: true);
        if (start >= before) throw Invalid("from must not be later than to.");

        return new OrderFilter(parsedStatus, start, before);
    }

    /// <summary>
    /// A date-only end covers that whole UTC day. A timestamp end includes that instant.
    /// Timestamps without an offset are read as UTC.
    /// </summary>
    private static DateTime? ParseBound(string? text, string field, bool inclusiveEnd)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();

        DateTime value;
        TimeSpan step;
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            (value, step) = (date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), TimeSpan.FromDays(1));
        else if (DateTimeOffset.TryParseExact(text, TimestampFormats, CultureInfo.InvariantCulture,
                     DateTimeStyles.AssumeUniversal, out var timestamp))
            (value, step) = (timestamp.UtcDateTime, TimeSpan.FromTicks(1));   // datetime2 has tick precision
        else
            throw Invalid($"{field} must be a date such as 2026-12-25 or an ISO 8601 timestamp.");

        if (!inclusiveEnd) return value;
        return value <= DateTime.MaxValue - step ? value + step : DateTime.MaxValue;
    }

    private static DomainException Invalid(string message) => new("VALIDATION_ERROR", message);
}
