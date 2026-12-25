// ProductVariantConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> b)
    {
        b.Property(v => v.Label).IsRequired().HasMaxLength(60);
        b.HasQueryFilter(v => !v.Product.IsDeleted);

        b.HasMany(v => v.Options).WithOne(o => o.ProductVariant)
            .HasForeignKey(o => o.ProductVariantId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProductVariantOptionConfiguration : IEntityTypeConfiguration<ProductVariantOption>
{
    public void Configure(EntityTypeBuilder<ProductVariantOption> b)
    {
        b.Property(o => o.Value).IsRequired().HasMaxLength(100);
        b.HasQueryFilter(o => !o.ProductVariant.Product.IsDeleted);
    }
}