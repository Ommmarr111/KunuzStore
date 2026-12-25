using FluentValidation;
using Kunuz.Application.Catalog;
using Kunuz.Application.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kunuz.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<CatalogService>();
        services.AddScoped<OrderService>();
        return services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
    }
}
