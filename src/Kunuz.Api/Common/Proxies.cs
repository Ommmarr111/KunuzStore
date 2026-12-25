using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace Kunuz.Api.Common;

/// <summary>
/// X-Forwarded-* is ignored unless the sender is listed in Proxy:KnownProxies or Proxy:KnownNetworks.
/// Each accepts a comma-separated value or an array.
/// </summary>
public static class Proxies
{
    public static void UseTrustedProxies(this WebApplication app)
    {
        if (CreateOptions(app.Configuration) is { } options)
            app.UseForwardedHeaders(options);
        else if (!app.Environment.IsDevelopment())
            app.Logger.LogWarning("No trusted proxy is configured. If this API runs behind one, set Proxy:KnownProxies "
                + "or Proxy:KnownNetworks; otherwise all clients share the proxy's rate limit");
    }

    public static ForwardedHeadersOptions? CreateOptions(IConfiguration configuration)
    {
        var proxies = Read(configuration, "Proxy:KnownProxies");
        var networks = Read(configuration, "Proxy:KnownNetworks");
        if (proxies.Length == 0 && networks.Length == 0) return null;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            // No hop limit (Cloudflare in front of Nginx is two), because every hop must itself be trusted.
            ForwardLimit = null,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        foreach (var proxy in proxies)
            options.KnownProxies.Add(IPAddress.TryParse(proxy, out var address)
                ? address
                : throw new InvalidOperationException($"Proxy:KnownProxies contains '{proxy}', which is not an IP address."));
        foreach (var network in networks)
            options.KnownIPNetworks.Add(IPNetwork.TryParse(network, out var parsed) && parsed.PrefixLength > 0
                ? parsed
                : throw new InvalidOperationException(
                    $"Proxy:KnownNetworks contains '{network}', which is not a specific CIDR range such as 10.0.0.0/8."));
        return options;
    }

    private static string[] Read(IConfiguration configuration, string key)
    {
        var section = configuration.GetSection(key);
        return [.. section.GetChildren().Select(c => c.Value).Prepend(section.Value)
            .SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
    }
}
