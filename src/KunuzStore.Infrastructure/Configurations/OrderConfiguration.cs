// OrderConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        // الـId بيتولّد في الـdomain، فمحتاجين EF ميحاولش يولّده
        b.Property(o => o.Id).ValueGeneratedNever();

        b.Property(o => o.OrderNumber).IsRequired().HasMaxLength(20);
        b.Property(o => o.CustomerName).IsRequired().HasMaxLength(100);
        b.Property(o => o.CustomerPhone).IsRequired().HasMaxLength(15);
        b.Property(o => o.Governorate).IsRequired().HasMaxLength(40);
        b.Property(o => o.Address).IsRequired().HasMaxLength(300);
        b.Property(o => o.Notes).HasMaxLength(500);
        b.Property(o => o.IdempotencyKey).IsRequired().HasMaxLength(100);
        b.Property(o => o.Total).HasPrecision(10, 2);
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);

        b.HasIndex(o => o.OrderNumber).IsUnique();
        b.HasIndex(o => o.IdempotencyKey).IsUnique();
        b.HasIndex(o => o.Status);
        b.HasIndex(o => o.CreatedAt);

        // OrderItem مفيهاش OrderId property، فـEF بيعمله shadow property
        b.HasMany(o => o.Items).WithOne()
            .HasForeignKey("OrderId").IsRequired().OnDelete(DeleteBehavior.Cascade);

        // Items collection read-only وراها field اسمه _items
        b.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}