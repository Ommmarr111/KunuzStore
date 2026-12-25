using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Infrastructure.Persistence;

public class KunuzDbContext(DbContextOptions<KunuzDbContext> options) : DbContext(options), IKunuzDbContext
{
    public const string OrderNumbersSequence = "OrderNumbers";

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>(OrderNumbersSequence).StartsAt(1001);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KunuzDbContext).Assembly);
    }
}
