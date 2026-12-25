using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kunuz.Infrastructure.Persistence.Configurations;

public class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> b)
    {
        b.Property(a => a.Username).HasMaxLength(AdminUser.UsernameMaxLength);
        b.Property(a => a.PasswordHash).HasMaxLength(AdminUser.PasswordHashMaxLength);
        b.HasIndex(a => a.Username).IsUnique();
    }
}
