using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.Property(c => c.Name).HasMaxLength(Category.NameMaxLength);
        b.Property(c => c.Icon).HasMaxLength(Category.IconMaxLength);
        b.Property(c => c.Color).HasMaxLength(Category.ColorMaxLength);

        // Restrict: حذف قسم رئيسي مينفعش يمسح أقسامه الفرعية بالغلط
        b.HasOne<Category>().WithMany()
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
