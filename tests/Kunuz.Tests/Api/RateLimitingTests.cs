using System.Net;
using System.Net.Http.Json;
using Kunuz.Api.Common;
using Kunuz.Tests.Integration;

namespace Kunuz.Tests.Api;

public class RateLimitingTests
{
    // Invalid orders are rejected before any query runs, so no database is needed here.
    [Fact]
    public async Task Sixth_order_in_a_minute_gets_429_in_the_envelope()
    {
        await using var api = ApiFixture.CreateApi("Server=unused");
        var client = api.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/orders", new { items = Array.Empty<object>() });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("\"code\":\"VALIDATION_ERROR\"", await response.Content.ReadAsStringAsync());
        }

        // A forged forwarding header must not buy a fresh allowance.
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.9");
        var rejected = await client.PostAsJsonAsync("/api/v1/orders", new { items = Array.Empty<object>() });
        var body = await rejected.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("\"success\":false", body);
        Assert.Contains("\"code\":\"RATE_LIMITED\"", body);
        Assert.InRange(rejected.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
    }

    [Theory]
    [InlineData("203.0.113.9", "::ffff:203.0.113.9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("203.0.113.9", "203.0.113.10", false)]
    public void Client_key_groups_addresses_of_one_client(string a, string b, bool same)
        => Assert.Equal(same, RateLimiting.ClientKey(IPAddress.Parse(a)) == RateLimiting.ClientKey(IPAddress.Parse(b)));
}
