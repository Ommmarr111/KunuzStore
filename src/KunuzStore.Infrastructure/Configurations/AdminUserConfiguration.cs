// AdminUserConfiguration.cs
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KunuzStore.Infrastructure.Configurations;

public class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> b)
    {
        b.Property(a => a.Username).IsRequired().HasMaxLength(50);
        b.Property(a => a.PasswordHash).IsRequired().HasMaxLength(100);
        b.HasIndex(a => a.Username).IsUnique();
    }
}