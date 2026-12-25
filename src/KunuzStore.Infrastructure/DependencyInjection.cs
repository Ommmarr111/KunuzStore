// KunuzStore.Infrastructure/DependencyInjection.cs
using KunuzStore.Application.Common.Interfaces;
using KunuzStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KunuzStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<KunuzDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 5)));

        services.AddScoped<IKunuzDbContext>(sp => sp.GetRequiredService<KunuzDbContext>());
        return services;
    }
}