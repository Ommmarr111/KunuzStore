using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.Property(o => o.Id)
            .HasDefaultValueSql($"NEXT VALUE FOR [{KunuzDbContext.OrderNumbersSequence}]");

        b.Property(o => o.CustomerName).HasMaxLength(Order.CustomerNameMaxLength);
        b.Property(o => o.CustomerPhone).HasMaxLength(Order.CustomerPhoneMaxLength);
        b.Property(o => o.Governorate).HasMaxLength(Order.GovernorateMaxLength);
        b.Property(o => o.Address).HasMaxLength(Order.AddressMaxLength);
        b.Property(o => o.Notes).HasMaxLength(Order.NotesMaxLength);
        b.Property(o => o.IdempotencyKey).HasMaxLength(Order.IdempotencyKeyMaxLength);
        b.Property(o => o.Total).HasPrecision(18, 2);
        b.Property(o => o.RowVersion).IsRowVersion();

        b.Property(o => o.Status).HasMaxLength(20).HasConversion(
            status => status.ToString().ToLowerInvariant(),
            value => Enum.Parse<OrderStatus>(value, true));

        // datetime2 loses the kind; restore it so the API emits "...Z" and browsers convert correctly.
        b.Property(o => o.CreatedAt).HasConversion(
            value => value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        // Nullable, so EF makes this unique index filtered (IS NOT NULL).
        b.HasIndex(o => o.IdempotencyKey).IsUnique();
        b.HasIndex(o => new { o.Status, o.CreatedAt });
        b.HasIndex(o => o.CreatedAt);

        b.HasMany(o => o.Items).WithOne()
            .HasForeignKey("OrderId").IsRequired().OnDelete(DeleteBehavior.Cascade);
    }
}
