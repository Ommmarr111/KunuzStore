using System.Net;
using System.Net.Http.Json;
using Kunuz.Api.Common;
using Kunuz.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kunuz.Tests.Api;

public sealed class SecurityTests : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _api = ApiFixture.CreateApi("Server=127.0.0.1,1;Connect Timeout=1");

    // ---- Headers ----

    [Theory]
    [InlineData("GET", "/api/v1/nope", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/admin/stats", HttpStatusCode.Unauthorized)]
    [InlineData("POST", "/api/v1/orders", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("GET", "/api/v1/health", HttpStatusCode.ServiceUnavailable)]
    public async Task Security_headers_are_on_every_response(string method, string path, HttpStatusCode status)
    {
        var response = await _api.CreateClient().SendAsync(new HttpRequestMessage(new(method), path));
        Assert.Equal(status, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    /// <summary>A malformed connection string fails inside the action, so this goes through the exception handler.</summary>
    [Fact]
    public async Task Security_and_cors_headers_survive_an_unhandled_exception()
    {
        await using var broken = ApiFixture.CreateApi("not a connection string");
        var response = await SendAsync(broken, HttpMethod.Get, "/api/v1/categories", ApiFixture.AllowedOrigin);

        await response.AssertErrorAsync(HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        AssertSecurityHeaders(response);
        Assert.Equal(ApiFixture.AllowedOrigin, Header(response, "Access-Control-Allow-Origin"));
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", Header(response, "Content-Security-Policy"));
        Assert.Equal("no-store", Header(response, "Cache-Control"));
    }

    [Fact]
    public async Task Api_docs_exist_only_in_development()
    {
        await using var development = _api.WithWebHostBuilder(host => host.UseEnvironment("Development"));
        foreach (var path in new[] { "/openapi/v1.json", "/scalar/" })
        {
            Assert.Equal(HttpStatusCode.OK, (await development.CreateClient().GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _api.CreateClient().GetAsync(path)).StatusCode);
        }
    }

    // ---- CORS ----

    [Fact]
    public async Task Preflight_allows_the_storefront_and_the_headers_it_sends()
    {
        var response = await PreflightAsync(ApiFixture.AllowedOrigin, "/api/v1/orders", "POST", "content-type,idempotency-key");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(ApiFixture.AllowedOrigin, Header(response, "Access-Control-Allow-Origin"));
        Assert.Contains("Idempotency-Key", Header(response, "Access-Control-Allow-Headers"));
        Assert.Equal("600", Header(response, "Access-Control-Max-Age"));
        Assert.Null(Header(response, "Access-Control-Allow-Credentials"));

        // Admin preflights carry no token, so they must not be answered with 401.
        var admin = await PreflightAsync(ApiFixture.AllowedOrigin, $"/api/v1/admin/products/{Guid.NewGuid()}", "PATCH", "authorization");
        Assert.Equal(HttpStatusCode.NoContent, admin.StatusCode);
        Assert.Contains("PATCH", Header(admin, "Access-Control-Allow-Methods"));
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://kunuz.example")]
    [InlineData("https://kunuz.example.evil.example")]
    [InlineData("null")]
    public async Task Other_origins_get_no_cors_headers(string origin)
    {
        var preflight = await PreflightAsync(origin, "/api/v1/orders", "POST", "content-type");
        var actual = await SendAsync(_api, HttpMethod.Get, "/api/v1/nope", origin);

        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode);
        Assert.Null(Header(preflight, "Access-Control-Allow-Origin"));
        Assert.Null(Header(actual, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task The_storefront_can_read_401_and_429_and_preflights_use_no_allowance()
    {
        for (var i = 0; i < 10; i++) await PreflightAsync(ApiFixture.AllowedOrigin, "/api/v1/orders", "POST", "content-type");

        var unauthorized = await SendAsync(_api, HttpMethod.Get, "/api/v1/admin/stats", ApiFixture.AllowedOrigin);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(ApiFixture.AllowedOrigin, Header(unauthorized, "Access-Control-Allow-Origin"));

        var statuses = new List<HttpStatusCode>();
        HttpResponseMessage last = default!;
        for (var i = 0; i < 6; i++)
            statuses.Add((last = await SendAsync(_api, HttpMethod.Post, "/api/v1/orders", ApiFixture.AllowedOrigin)).StatusCode);

        Assert.Equal([.. Enumerable.Repeat(HttpStatusCode.BadRequest, 5), HttpStatusCode.TooManyRequests], statuses);
        Assert.Equal(ApiFixture.AllowedOrigin, Header(last, "Access-Control-Allow-Origin"));
        Assert.Equal("Retry-After", Header(last, "Access-Control-Expose-Headers"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    [InlineData("https://kunuz.example,*")]
    [InlineData("kunuz.example")]
    [InlineData("https://kunuz.example/shop")]
    public void Startup_fails_on_a_missing_or_unsafe_allowed_origin(string origin)
    {
        using var api = ApiFixture.CreateApi("Server=unused", ("ALLOWED_ORIGIN", origin));
        Assert.Contains("ALLOWED_ORIGIN", Assert.Throws<InvalidOperationException>(() => api.CreateClient()).Message);
    }

    [Fact]
    public void Origins_are_comma_separated_with_a_localhost_default_in_development_only()
    {
        Assert.Equal(["https://a.com", "https://www.a.com"], Cors.ParseOrigins(" https://a.com/ , https://www.a.com,", false));
        Assert.Equal(["http://localhost:5173"], Cors.ParseOrigins(null, isDevelopment: true));
        Assert.Throws<InvalidOperationException>(() => Cors.ParseOrigins("*", isDevelopment: true));
    }

    private Task<HttpResponseMessage> PreflightAsync(string origin, string path, string method, string headers)
        => SendAsync(_api, HttpMethod.Options, path, origin,
            ("Access-Control-Request-Method", method), ("Access-Control-Request-Headers", headers));

    private static Task<HttpResponseMessage> SendAsync(WebApplicationFactory<Program> api, HttpMethod method, string path,
        string origin, params (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(method, path) { Headers = { { "Origin", origin } } };
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(new { });
        foreach (var (name, value) in headers) request.Headers.Add(name, value);
        return api.CreateClient().SendAsync(request);
    }

    private static string? Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;

    public ValueTask DisposeAsync() => _api.DisposeAsync();
}
