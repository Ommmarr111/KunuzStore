using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("order_items", t => t.HasCheckConstraint("CK_order_items_Qty", "[Qty] > 0"));

        b.Property(i => i.Name).HasMaxLength(Product.NameMaxLength);
        b.Property(i => i.Price).HasPrecision(18, 2);
        b.Property(i => i.VariantLabel).HasMaxLength(ProductVariant.LabelMaxLength);
        b.Property(i => i.VariantChoice).HasMaxLength(ProductVariant.OptionMaxLength);

        // ProductId عمداً مش foreign key: ده snapshot مستقل عن المنتج. الـindex للتقارير بس.
        b.HasIndex(i => i.ProductId);
    }
}
