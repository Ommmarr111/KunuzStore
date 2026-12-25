using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

internal static class UtcDateTime
{
    /// <summary>datetime2 loses the kind; restore it so the API emits "...Z" and browsers convert correctly.</summary>
    public static PropertyBuilder<DateTime> IsUtc(this PropertyBuilder<DateTime> property)
        => property.HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
