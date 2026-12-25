using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Kunuz.Infrastructure.Auth;
using Kunuz.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kunuz.Tests.Api;

/// <summary>Everything here is decided before a query runs, so no database is needed.</summary>
public sealed class AuthTests : IAsyncDisposable
{
    private const string Secret = "test-secret-that-is-at-least-32-bytes";
    private readonly WebApplicationFactory<Program> _api = ApiFixture.CreateApi("Server=unused");

    [Theory]
    [InlineData("")]
    [InlineData("only-31-bytes-long-0123456789ab")]
    public void Startup_fails_without_a_strong_jwt_secret(string secret)
    {
        using var api = ApiFixture.CreateApi("Server=unused", ("JWT_SECRET", secret));
        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());
        Assert.Contains("JWT_SECRET", error.Message);
    }

    [Fact]
    public async Task Every_admin_route_except_login_needs_a_token()
    {
        var client = _api.CreateClient();
        var routes = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("api/v1/admin") && e.RoutePattern.RawText != "api/v1/admin/login")
            .ToList();
        Assert.NotEmpty(routes);

        foreach (var route in routes)
        {
            var method = route.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods.Single();
            var path = "/" + route.RoutePattern.RawText!.Replace("{id:guid}", Guid.NewGuid().ToString()).Replace("{id}", "KZ-1001");
            var response = await client.SendAsync(new HttpRequestMessage(new(method), path));
            await response.AssertErrorAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        }
    }

    [Fact]
    public async Task Forged_expired_and_foreign_tokens_are_rejected()
    {
        string[] bad =
        [
            "garbage",
            Token(secret: "another-secret-that-is-32-bytes-long"),
            Token(expires: DateTime.UtcNow.AddMinutes(-5)),
            Token(audience: "someone-else"),
            Token(issuer: "someone-else"),
            Token(algorithm: SecurityAlgorithms.HmacSha512, secret: Secret + Secret),
            new JsonWebTokenHandler().CreateToken($$"""{"iss":"{{JwtOptions.Issuer}}","aud":"{{JwtOptions.Audience}}","exp":4102444800}"""),
        ];
        foreach (var token in bad)
            await (await DeleteProductAsync(_api, token)).AssertErrorAsync(HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Forbidden_responses_use_the_envelope()
    {
        await using var strict = _api.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
            services.AddAuthorization(o => o.DefaultPolicy = new AuthorizationPolicyBuilder().RequireClaim("never").Build())));

        await (await DeleteProductAsync(strict, Token())).AssertErrorAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Eleventh_login_attempt_gets_429_in_the_envelope()
    {
        var client = _api.CreateClient();
        for (var i = 0; i < 10; i++)
            await (await client.PostAsJsonAsync("/api/v1/admin/login", new { username = "owner" }))
                .AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var rejected = await client.PostAsJsonAsync("/api/v1/admin/login", new { username = "owner" });
        await rejected.AssertErrorAsync(HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.InRange(rejected.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 10, 15);
    }

    private static Task<HttpResponseMessage> DeleteProductAsync(WebApplicationFactory<Program> api, string token)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.DeleteAsync($"/api/v1/admin/products/{Guid.NewGuid()}");
    }

    private static string Token(string secret = Secret, string issuer = JwtOptions.Issuer,
        string audience = JwtOptions.Audience, DateTime? expires = null, string algorithm = SecurityAlgorithms.HmacSha256)
        => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddHours(-1),
            Expires = expires ?? DateTime.UtcNow.AddHours(1),
            SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), algorithm),
        });

    public ValueTask DisposeAsync() => _api.DisposeAsync();
}
