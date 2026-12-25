using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Common.Interfaces;

public interface IKunuzDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<Order> Orders { get; }
    DbSet<AdminUser> AdminUsers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
