// OrderItemConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Persistence.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.Name).IsRequired().HasMaxLength(150);
        b.Property(i => i.Price).HasPrecision(10, 2);
        b.Property(i => i.VariantLabel).HasMaxLength(60);
        b.Property(i => i.VariantChoice).HasMaxLength(100);

        // ProductId عمداً مش foreign key: ده snapshot، ولازم تقدر تحذف منتج
        // من غير ما تلمس تاريخ الأوردرات. الـindex للتقارير بس.
        b.HasIndex(i => i.ProductId);
    }
}