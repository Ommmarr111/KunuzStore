using Kunuz.Domain.Entities;
using Kunuz.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Kunuz.Tests.Integration;

/// <summary>The real API against a throwaway SQL Server 2022, built with the real migrations.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public WebApplicationFactory<Program> Api { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        Api = CreateApi(_sql.GetConnectionString(), ordersPerMinute: 1000);
        await UseDbAsync(db => db.Database.MigrateAsync());
    }

    public static WebApplicationFactory<Program> CreateApi(string connectionString, int ordersPerMinute = 5)
        => new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("ConnectionStrings:DefaultConnection", connectionString)
                .UseSetting("RateLimiting:OrdersPerMinute", ordersPerMinute.ToString()));

    public async Task<Category> AddCategoryAsync(string name = "سجاد", Guid? parentId = null)
    {
        var category = Category.Create(name, "LayoutGrid", "#A6472E", parentId);
        await UseDbAsync(db => { db.Categories.Add(category); return db.SaveChangesAsync(); });
        return category;
    }

    public async Task AddProductsAsync(params Product[] products)
        => await UseDbAsync(db => { db.Products.AddRange(products); return db.SaveChangesAsync(); });

    public async Task UseDbAsync(Func<KunuzDbContext, Task> action)
    {
        await using var scope = Api.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<KunuzDbContext>());
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _sql.DisposeAsync();
    }
}

/// <summary>Shares one container across all integration tests; SQL Server needs about 2 GB of memory.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
