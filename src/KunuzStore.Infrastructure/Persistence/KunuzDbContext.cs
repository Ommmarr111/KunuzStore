using KunuzStore.Application.Common.Interfaces;
using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace KunuzStore.Infrastructure.Persistence;

public class KunuzDbContext(DbContextOptions<KunuzDbContext> options)
    : DbContext(options), IKunuzDbContext
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductVariantOption> ProductVariantOptions => Set<ProductVariantOption>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(KunuzDbContext).Assembly);
}