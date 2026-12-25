using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Application.Orders;
using Kunuz.Domain.Entities;
using Kunuz.Infrastructure.Auth;
using Kunuz.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Kunuz.Tests.Integration;

/// <summary>The real API against a throwaway SQL Server 2022, built with the real migrations.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string AllowedOrigin = "https://kunuz.example";
    public const string AdminUsername = "owner";
    public const string AdminPassword = "correct horse battery";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString => _sql.GetConnectionString();
    public WebApplicationFactory<Program> Api { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();

        // The admin is seeded while the API starts, so the tables must exist first.
        await MigrateAsync(ConnectionString);

        Api = CreateApi(ConnectionString,
            ("RateLimiting:OrdersPerMinute", "1000"), ("RateLimiting:LoginsPer15Minutes", "1000"),
            ("ADMIN_USERNAME", AdminUsername), ("ADMIN_PASSWORD", AdminPassword));
    }

    public static async Task MigrateAsync(string connectionString)
    {
        await using var db = new KunuzDbContext(
            new DbContextOptionsBuilder<KunuzDbContext>().UseSqlServer(connectionString).Options);
        await db.Database.MigrateAsync();
    }

    public static WebApplicationFactory<Program> CreateApi(
        string connectionString, params (string Key, string Value)[] settings)
        => new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            // Not Development: that would load the developer's own User Secrets into the tests.
            host.UseEnvironment("Testing");
            host.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            host.UseSetting("JWT_SECRET", "test-secret-that-is-at-least-32-bytes");
            host.UseSetting("ALLOWED_ORIGIN", AllowedOrigin);
            foreach (var key in new[] { "ADMIN_USERNAME", "ADMIN_PASSWORD", "CLOUDINARY_CLOUD_NAME", "TELEGRAM_BOT_TOKEN" })
                host.UseSetting(key, "");
            foreach (var (key, value) in settings) host.UseSetting(key, value);

            host.ConfigureTestServices(services => services
                .AddSingleton<IStorageService, FakeStorageService>()
                .AddSingleton<IOrderNotifier, SpyOrderNotifier>());
        });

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

internal static class ApiExtensions
{
    public static HttpClient CreateAdminClient(this WebApplicationFactory<Program> api)
    {
        var client = api.CreateClient();
        using var scope = api.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<AdminAuthService>().IssueToken(AdminUser.Create("test", "x"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }
}

internal sealed class FakeStorageService : IStorageService
{
    public List<byte[]> Uploads { get; } = [];

    public async Task<string> UploadImageAsync(Stream content, CancellationToken ct)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, ct);
        Uploads.Add(copy.ToArray());
        return $"https://images.example.com/{Uploads.Count}";
    }
}

internal sealed class SpyOrderNotifier : IOrderNotifier
{
    public ConcurrentQueue<OrderDto> Orders { get; } = [];
    public void OrderCreated(OrderDto order) => Orders.Enqueue(order);
}

/// <summary>Shares one container across all integration tests; SQL Server needs about 2 GB of memory.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
