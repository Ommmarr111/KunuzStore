using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Kunuz.Api.Common;

public static class RateLimiting
{
    public const string OrdersPolicy = "orders";
    public const string LoginPolicy = "login";

    public static IServiceCollection AddKunuzRateLimiting(this IServiceCollection services, IConfiguration configuration)
        => services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                var response = context.HttpContext.Response;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await response.WriteAsJsonAsync(ApiResponse.FromStatusCode(StatusCodes.Status429TooManyRequests), ct);
            };

            options.AddPerClientLimit(OrdersPolicy,
                configuration.GetValue("RateLimiting:OrdersPerMinute", 5), TimeSpan.FromMinutes(1));
            options.AddPerClientLimit(LoginPolicy,
                configuration.GetValue("RateLimiting:LoginsPer15Minutes", 10), TimeSpan.FromMinutes(15));
        });

    private static void AddPerClientLimit(this RateLimiterOptions options, string policy, int permits, TimeSpan window)
        => options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
            ClientKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window }));

    /// <summary>One IPv6 customer controls a whole /64, so the limit applies to that prefix, not one address.</summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
