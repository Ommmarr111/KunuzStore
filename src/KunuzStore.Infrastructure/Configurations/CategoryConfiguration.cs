using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.Property(c => c.Name).IsRequired().HasMaxLength(60);
        b.Property(c => c.Icon).IsRequired().HasMaxLength(40);
        b.Property(c => c.Color).IsRequired().HasMaxLength(7);

        // Restrict: حذف قسم رئيسي مينفعش يمسح أقسامه الفرعية بالغلط
        b.HasOne(c => c.ParentCategory)
            .WithMany(c => c.SubCategories)
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(c => c.ParentCategoryId);
    }
}