using Kunuz.Application.Common.Interfaces;
using Kunuz.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kunuz.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<KunuzDbContext>(options => options.UseSqlServer(connectionString, sql => sql
            .EnableRetryOnFailure(maxRetryCount: 5)
            .UseCompatibilityLevel(160)));   // SQL Server 2022: JSON is stored as nvarchar(max)

        services.AddScoped<IKunuzDbContext>(sp => sp.GetRequiredService<KunuzDbContext>());

        services.AddHealthChecks()
            .AddSqlServer(connectionString, name: "database", timeout: TimeSpan.FromSeconds(5));

        return services;
    }
}
