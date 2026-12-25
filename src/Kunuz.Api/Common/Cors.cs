using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Kunuz.Api.Common;

public static class Cors
{
    private const string DevelopmentOrigin = "http://localhost:5173";

    public static IServiceCollection AddKunuzCors(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure(options => options.AddDefaultPolicy(policy => policy
                .WithOrigins(ParseOrigins(configuration["ALLOWED_ORIGIN"], environment.IsDevelopment()))
                .WithMethods("GET", "POST", "PATCH", "DELETE")
                .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
                .WithExposedHeaders("Retry-After")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10))))
            .ValidateOnStart();   // builds the policy at startup, so a bad ALLOWED_ORIGIN stops the app
        return services;
    }

    public static string[] ParseOrigins(string? setting, bool isDevelopment)
    {
        var origins = (setting ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(o => o.TrimEnd('/')).ToArray();

        if (origins.Length == 0)
            return isDevelopment
                ? [DevelopmentOrigin]
                : throw new InvalidOperationException(
                    "ALLOWED_ORIGIN is missing. Set it to the storefront's origin, e.g. https://example.com,https://www.example.com.");

        foreach (var origin in origins)
            if (origin.Contains('*') || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("https" or "http") || uri.PathAndQuery != "/" || uri.Fragment != "" || uri.UserInfo != "")
                throw new InvalidOperationException(
                    $"ALLOWED_ORIGIN contains '{origin}'. Each entry must be an exact origin such as https://example.com; wildcards are not allowed.");

        return origins;
    }
}
