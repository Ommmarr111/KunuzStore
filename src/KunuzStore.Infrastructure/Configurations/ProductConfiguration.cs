// ProductConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.Property(p => p.Name).IsRequired().HasMaxLength(150);
        b.Property(p => p.Description).IsRequired().HasMaxLength(2000);
        b.Property(p => p.Price).HasPrecision(10, 2);
        b.Property(p => p.OldPrice).HasPrecision(10, 2);
        b.Property(p => p.RowVersion).IsRowVersion();

        b.HasQueryFilter(p => !p.IsDeleted);   // soft delete
        b.HasIndex(p => p.CategoryId);

        // Restrict: مينفعش تمسح قسم لسه فيه منتجات
        b.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(p => p.Images).WithOne(i => i.Product)
            .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);

        b.HasMany(p => p.Variants).WithOne(v => v.Product)
            .HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}