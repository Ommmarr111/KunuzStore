using Kunuz.Application.Common.Interfaces;
using Kunuz.Infrastructure.Auth;
using Kunuz.Infrastructure.Notifications;
using Kunuz.Infrastructure.Persistence;
using Kunuz.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kunuz.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        services.AddDbContext<KunuzDbContext>(options => options.UseSqlServer(connectionString, sql => sql
            .EnableRetryOnFailure(maxRetryCount: 5)
            .UseCompatibilityLevel(160)));   // SQL Server 2022: JSON is stored as nvarchar(max)

        services.AddScoped<IKunuzDbContext>(sp => sp.GetRequiredService<KunuzDbContext>());

        services.AddHealthChecks()
            .AddSqlServer(connectionString, name: "database", timeout: TimeSpan.FromSeconds(5));

        // Validated when the app starts rather than while it is built, so EF tooling works without the secret.
        services.AddOptions<JwtOptions>()
            .Configure(options => options.Secret = configuration["JWT_SECRET"] ?? "")
            .Validate(options => options.IsValid, $"JWT_SECRET is missing or shorter than {JwtOptions.MinSecretBytes} bytes.")
            .ValidateOnStart();
        services.AddScoped<AdminAuthService>();
        services.AddHostedService<AdminSeeder>();

        services.AddSingleton<IStorageService, CloudinaryStorageService>();

        services.AddSingleton<TelegramOrderNotifier>();
        services.AddSingleton<IOrderNotifier>(sp => sp.GetRequiredService<TelegramOrderNotifier>());
        services.AddHostedService(sp => sp.GetRequiredService<TelegramOrderNotifier>());

        return services;
    }
}
