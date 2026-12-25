// ProductImageConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.Property(i => i.Url).IsRequired().HasMaxLength(500);
        b.HasQueryFilter(i => !i.Product.IsDeleted);   // نفس فلتر Product، بيمنع تحذير EF
    }
}