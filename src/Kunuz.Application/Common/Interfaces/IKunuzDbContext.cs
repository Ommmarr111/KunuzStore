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

    /// <summary>True only when the save failed because another order already uses the same idempotency key.</summary>
    bool IsDuplicateIdempotencyKey(DbUpdateException exception);

    /// <summary>True when a referenced row vanished, or a deleted one is still referenced.</summary>
    bool IsForeignKeyViolation(DbUpdateException exception);
}
