using System.Net;
using System.Net.Http.Json;
using Kunuz.Api.Common;
using Kunuz.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kunuz.Tests.Api;

/// <summary>Uses the order rate limit to observe which address the API believes a request came from.</summary>
public class ProxyTests
{
    private const string Nginx = "10.0.0.5";
    private const string Cloudflare = "173.245.48.7";

    [Fact]
    public async Task Without_configuration_a_forged_header_changes_nothing()
    {
        await using var api = CreateApi();
        await ExhaustAsync(api, "198.51.100.1", forwardedFor: null);

        Assert.True(await IsLimitedAsync(api, "198.51.100.1", "203.0.113.50"));
        Assert.False(await IsLimitedAsync(api, "198.51.100.2", null));
    }

    [Fact]
    public async Task Clients_behind_a_trusted_proxy_are_limited_separately()
    {
        await using var api = CreateApi(("Proxy:KnownProxies", Nginx));
        await ExhaustAsync(api, Nginx, "203.0.113.1");

        Assert.True(await IsLimitedAsync(api, Nginx, "203.0.113.1"));
        Assert.False(await IsLimitedAsync(api, Nginx, "203.0.113.2"));
        // Nginx appends the address it saw, so whatever the client put in front is ignored.
        Assert.True(await IsLimitedAsync(api, Nginx, "1.2.3.4, 203.0.113.1"));
    }

    [Fact]
    public async Task A_sender_that_is_not_the_proxy_cannot_forge_an_address()
    {
        await using var api = CreateApi(("Proxy:KnownProxies", Nginx));
        await ExhaustAsync(api, "198.51.100.1", "203.0.113.1");

        Assert.True(await IsLimitedAsync(api, "198.51.100.1", "203.0.113.99"));
        Assert.False(await IsLimitedAsync(api, Nginx, "203.0.113.1"));
    }

    [Fact]
    public async Task Two_trusted_hops_resolve_to_the_client()
    {
        await using var api = CreateApi(("Proxy:KnownProxies:0", Nginx), ("Proxy:KnownNetworks", "173.245.48.0/20, 103.21.244.0/22"));
        await ExhaustAsync(api, Nginx, $"203.0.113.1, {Cloudflare}");

        Assert.True(await IsLimitedAsync(api, Nginx, $"203.0.113.1, {Cloudflare}"));
        Assert.False(await IsLimitedAsync(api, Nginx, $"203.0.113.2, {Cloudflare}"));
    }

    [Theory]
    [InlineData("Proxy:KnownProxies", "nginx")]
    [InlineData("Proxy:KnownNetworks", "10.0.0.0")]
    [InlineData("Proxy:KnownNetworks", "0.0.0.0/0")]
    [InlineData("Proxy:KnownNetworks", "::/0")]
    public void Invalid_or_trust_everyone_settings_are_refused(string key, string value)
        => Assert.Contains(value, Assert.Throws<InvalidOperationException>(() => Proxies.CreateOptions(
            new ConfigurationBuilder().AddInMemoryCollection([new(key, value)]).Build())).Message);

    private static WebApplicationFactory<Program> CreateApi(params (string, string)[] settings)
        => ApiFixture.CreateApi("Server=unused", settings).WithWebHostBuilder(host =>
            host.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, FakeRemoteAddress>()));

    private static async Task ExhaustAsync(WebApplicationFactory<Program> api, string sender, string? forwardedFor)
    {
        for (var i = 0; i < 5; i++) Assert.False(await IsLimitedAsync(api, sender, forwardedFor));
    }

    private static async Task<bool> IsLimitedAsync(WebApplicationFactory<Program> api, string sender, string? forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = JsonContent.Create(new { }) };
        request.Headers.Add(FakeRemoteAddress.Header, sender);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        var response = await api.CreateClient().SendAsync(request);
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests });
        return response.StatusCode == HttpStatusCode.TooManyRequests;
    }

    /// <summary>The in-memory server has no socket, so this supplies the address of the machine that connected.</summary>
    private sealed class FakeRemoteAddress : IStartupFilter
    {
        public const string Header = "X-Test-Sender";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[Header].ToString());
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
