using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Infrastructure.Persistence;

public class KunuzDbContext(DbContextOptions<KunuzDbContext> options) : DbContext(options), IKunuzDbContext
{
    public const string OrderNumbersSequence = "OrderNumbers";
    public const string IdempotencyKeyIndex = "IX_Orders_IdempotencyKey";

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    // 2601: duplicate key in a unique index. 2627: unique constraint violation.
    public bool IsDuplicateIdempotencyKey(DbUpdateException exception)
        => exception.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains(IdempotencyKeyIndex, StringComparison.Ordinal);

    // 547: a FOREIGN KEY or CHECK constraint; only the former names an FK_ constraint.
    public bool IsForeignKeyViolation(DbUpdateException exception)
        => exception.InnerException is SqlException { Number: 547 } sql
            && sql.Message.Contains("\"FK_", StringComparison.Ordinal);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>(OrderNumbersSequence).StartsAt(1001);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KunuzDbContext).Assembly);
    }
}
