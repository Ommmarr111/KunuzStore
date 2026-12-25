using FluentValidation;
using Kunuz.Application.Admin;
using Kunuz.Application.Catalog;
using Kunuz.Application.Orders;
using Kunuz.Application.Uploads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kunuz.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CatalogCache>();
        services.AddScoped<CatalogService>();
        services.AddScoped<OrderService>();
        services.AddScoped<AdminCategoryService>();
        services.AddScoped<AdminProductService>();
        services.AddScoped<AdminOrderService>();
        services.AddScoped<ImageUploadService>();
        return services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
    }
}
