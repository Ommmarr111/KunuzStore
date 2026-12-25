using KunuzStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace KunuzStore.Application.Common.Interfaces;

public interface IKunuzDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<Order> Orders { get; }
    DbSet<AdminUser> AdminUsers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}