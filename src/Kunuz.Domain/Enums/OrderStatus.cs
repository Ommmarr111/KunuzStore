namespace Kunuz.Domain.Enums;

/// <summary>Stored in the database and serialized as lowercase keys ("new", "confirmed", ...).</summary>
public enum OrderStatus
{
    New,
    Confirmed,
    Preparing,
    Shipped,
    Delivered,
    Cancelled
}
