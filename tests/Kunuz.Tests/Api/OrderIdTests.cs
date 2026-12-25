using System.Net;
using System.Net.Http.Json;
using Kunuz.Tests.Integration;

namespace Kunuz.Tests.Api;

public class OrderIdTests
{
    /// <summary>No database here, which also proves a malformed id is refused without a query.</summary>
    [Fact]
    public async Task Malformed_order_ids_are_404_on_every_route()
    {
        await using var api = ApiFixture.CreateApi("Server=unused");
        var admin = api.CreateAdminClient();

        foreach (var id in new[] { "%20", "1001", "KZ-", "KZ-abc", "KZ-0", "KZ-01001", "KZ--1", "KZ-99999999999", "KZ-1%27--" })
        {
            await (await admin.GetAsync($"/api/v1/admin/orders/{id}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
            await (await admin.PatchAsJsonAsync($"/api/v1/admin/orders/{id}/status", new { status = "confirmed" }))
                .AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }
}
