using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Products_Price", "[Price] > 0");
            t.HasCheckConstraint("CK_Products_LiveHasCategory", "[IsDeleted] = 1 OR [CategoryId] IS NOT NULL");
        });

        b.Property(p => p.Name).HasMaxLength(Product.NameMaxLength);
        b.Property(p => p.Description).HasMaxLength(Product.DescriptionMaxLength);
        b.Property(p => p.Price).HasPrecision(18, 2);
        b.Property(p => p.OldPrice).HasPrecision(18, 2);
        b.Property(p => p.RowVersion).IsRowVersion();
        b.Property(p => p.CreatedAt).IsUtc().HasDefaultValueSql("SYSUTCDATETIME()");

        // Stored as JSON in nvarchar(max); always loaded and replaced together with the product.
        b.PrimitiveCollection(p => p.Images);
        b.OwnsMany(p => p.Variants, v =>
        {
            v.ToJson();
            v.PrimitiveCollection(x => x.Options);
        });

        b.HasQueryFilter(p => !p.IsDeleted);   // soft delete
        b.HasIndex(p => p.Featured);
        b.HasIndex(p => new { p.CreatedAt, p.Id }).IsDescending(true, false);   // storefront order: newest first

        // Restrict: مينفعش تمسح قسم لسه فيه منتجات
        b.HasOne<Category>().WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
