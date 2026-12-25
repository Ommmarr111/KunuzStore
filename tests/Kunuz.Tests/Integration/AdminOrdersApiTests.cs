using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Common;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;
using Kunuz.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AdminOrdersApiTests(ApiFixture fixture)
{
    private readonly HttpClient _admin = fixture.Api.CreateAdminClient();

    [Fact]
    public async Task List_includes_the_whole_last_day_newest_first()
    {
        // A year no other test uses, so the shared database cannot interfere.
        var lastTick = new DateTime(2001, 5, 11, 0, 0, 0, DateTimeKind.Utc).AddTicks(-1);
        var before = await AddOrderAsync(new DateTime(2001, 5, 8, 23, 59, 59, DateTimeKind.Utc));
        var first = await AddOrderAsync(new DateTime(2001, 5, 9, 0, 0, 0, DateTimeKind.Utc));
        var last = await AddOrderAsync(lastTick);
        var after = await AddOrderAsync(new DateTime(2001, 5, 11, 0, 0, 0, DateTimeKind.Utc));

        var data = await GetAsync("orders?from=2001-05-09&to=2001-05-10");

        Assert.Equal([last.Id, first.Id], Ids(data));
        Assert.Equal(2, data.GetProperty("total").GetInt32());
        Assert.Equal([before.Id], Ids(await GetAsync("orders?from=2001-05-08&to=2001-05-08")));
        Assert.Equal([after.Id], Ids(await GetAsync("orders?from=2001-05-11&to=2001-05-11")));
        Assert.Equal([first.Id], Ids(await GetAsync("orders?from=2001-05-09&to=2001-05-10&page=2&limit=1")));
        Assert.Equal(1, data.GetProperty("data")[0].GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task List_filters_by_every_status_key()
    {
        var day = new DateTime(2002, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var orders = new Dictionary<string, Order>
        {
            ["new"] = await AddOrderAsync(day),
            ["confirmed"] = await AddOrderAsync(day, OrderStatus.Confirmed),
            ["preparing"] = await AddOrderAsync(day, OrderStatus.Confirmed, OrderStatus.Preparing),
            ["shipped"] = await AddOrderAsync(day, OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.Shipped),
            ["delivered"] = await AddOrderAsync(day, OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered),
            ["cancelled"] = await AddOrderAsync(day, OrderStatus.Cancelled),
        };

        foreach (var (key, order) in orders)
        {
            var data = await GetAsync($"orders?status={key}&from=2002-01-01&to=2002-01-01");
            Assert.Equal([order.Id], Ids(data));
            Assert.Equal(key, data.GetProperty("data")[0].GetProperty("status").GetString());
        }
    }

    [Theory]
    [InlineData("status=done")]
    [InlineData("from=2026-12-26&to=2026-12-25")]
    [InlineData("to=25-12-2026")]
    public async Task Invalid_filters_are_400(string query)
        => await (await _admin.GetAsync($"/api/v1/admin/orders?{query}")).AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

    [Fact]
    public async Task Detail_and_status_accept_any_casing_and_404_on_malformed_ids()
    {
        var order = await AddOrderAsync();

        var detail = await GetAsync($"orders/kz-{order.Id}");
        Assert.Equal(OrderNumber.Format(order.Id), detail.GetProperty("id").GetString());
        Assert.Equal("01012345678", detail.GetProperty("customer").GetProperty("phone").GetString());

        foreach (var id in new[] { order.Id.ToString(), "KZ-", "KZ-abc", "KZ-0", "KZ-99999999999", "KZ-2147483647", "%20" })
        {
            await (await _admin.GetAsync($"/api/v1/admin/orders/{id}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
            await (await PatchStatusAsync(id, "confirmed")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }

    [Fact]
    public async Task Status_follows_the_state_machine()
    {
        var id = OrderNumber.Format((await AddOrderAsync()).Id);

        await (await PatchStatusAsync(id, "shipped")).AssertErrorAsync(HttpStatusCode.Conflict, "INVALID_STATUS_TRANSITION");
        foreach (var next in new[] { "confirmed", "preparing", "shipped", "delivered" })
        {
            var data = await (await PatchStatusAsync(id, next)).DataAsync();
            Assert.Equal(next, data.GetProperty("status").GetString());
            Assert.Equal(1, data.GetProperty("items").GetArrayLength());
        }
        await (await PatchStatusAsync(id, "cancelled")).AssertErrorAsync(HttpStatusCode.Conflict, "INVALID_STATUS_TRANSITION");
        Assert.Equal("delivered", (await GetAsync($"orders/{id}")).GetProperty("status").GetString());

        foreach (var bad in new[] { "done", "1", null })
            await (await PatchStatusAsync(id, bad)).AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task A_simultaneous_status_change_is_a_409_and_the_first_one_wins()
    {
        var order = await AddOrderAsync();
        await using var api = fixture.Api.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
            services.ConfigureDbContext<KunuzDbContext>(o => o.AddInterceptors(new CancelJustBeforeSave(order.Id)))));

        var response = await api.CreateAdminClient()
            .PatchAsJsonAsync($"/api/v1/admin/orders/KZ-{order.Id}/status", new { status = "confirmed" });

        await response.AssertErrorAsync(HttpStatusCode.Conflict, "CONFLICT");
        Assert.Equal("cancelled", (await GetAsync($"orders/KZ-{order.Id}")).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Stats_are_zero_when_empty_and_then_exclude_cancelled_orders_and_deleted_products()
    {
        // Its own database on the same server, so the totals are exact.
        var connection = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "KunuzStats" }.ConnectionString;
        await ApiFixture.MigrateAsync(connection);
        await using var api = ApiFixture.CreateApi(connection);
        var client = api.CreateAdminClient();

        await AssertStatsAsync(client, """{"productCount":0,"orderCount":0,"newOrderCount":0,"revenue":0}""");

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KunuzDbContext>();
            var category = Category.Create("سجاد", "LayoutGrid", "#A6472E");
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            var product = TestData.Product(category.Id, price: 100.25m);
            var deleted = TestData.Product(category.Id);
            deleted.Delete();
            db.Products.AddRange(product, deleted);
            await db.SaveChangesAsync();

            Order Make(int qty, params OrderStatus[] path)
            {
                var order = TestData.Order(OrderItem.FromProduct(product, qty, null));
                foreach (var status in path) order.ChangeStatus(status);
                return order;
            }
            db.Orders.AddRange(Make(1), Make(2, OrderStatus.Confirmed), Make(50, OrderStatus.Cancelled));
            await db.SaveChangesAsync();
        }

        await AssertStatsAsync(client, """{"productCount":1,"orderCount":3,"newOrderCount":1,"revenue":300.75}""");
    }

    [Fact]
    public async Task Only_a_newly_created_order_is_announced()
    {
        await using var api = fixture.Api.WithWebHostBuilder(_ => { });   // a fresh spy
        var spy = (SpyOrderNotifier)api.Services.GetRequiredService<IOrderNotifier>();
        var client = api.CreateClient();
        var product = await AddProductAsync();
        var key = Guid.NewGuid().ToString();

        Task<HttpResponseMessage> PostAsync(int qty)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
            {
                Content = JsonContent.Create(new
                {
                    customer = new { name = "أحمد", phone = "01012345678", governorate = "القاهرة", address = "شارع التحرير" },
                    items = new[] { new { productId = product.Id, qty } },
                }),
            };
            request.Headers.Add("Idempotency-Key", key);
            return client.SendAsync(request);
        }

        // Concurrent, so both kinds of replay happen: by lookup and by losing the insert race.
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostAsync(1)));
        await (await PostAsync(1)).DataAsync(HttpStatusCode.OK);
        await (await PostAsync(2)).AssertErrorAsync(HttpStatusCode.Conflict, "IDEMPOTENCY_KEY_REUSED");
        await (await PostAsync(0)).AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var created = await Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created).DataAsync(HttpStatusCode.Created);
        Assert.Equal(created.GetProperty("id").GetString(), Assert.Single(spy.Orders).Id);
    }

    private static async Task AssertStatsAsync(HttpClient client, string expected)
    {
        var stats = await (await client.GetAsync("/api/v1/admin/stats")).DataAsync();
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(expected).RootElement, stats), stats.GetRawText());
    }

    private async Task<Product> AddProductAsync()
    {
        var product = TestData.Product((await fixture.AddCategoryAsync()).Id);
        await fixture.AddProductsAsync(product);
        return product;
    }

    private async Task<Order> AddOrderAsync(DateTime? createdAt = null, params OrderStatus[] path)
    {
        var order = TestData.Order("01012345678", null, [OrderItem.FromProduct(await AddProductAsync(), 1, null)], createdAt);
        foreach (var status in path) order.ChangeStatus(status);
        await fixture.UseDbAsync(db => { db.Orders.Add(order); return db.SaveChangesAsync(); });
        return order;
    }

    private async Task<JsonElement> GetAsync(string path) => await (await _admin.GetAsync($"/api/v1/admin/{path}")).DataAsync();

    private Task<HttpResponseMessage> PatchStatusAsync(string id, string? status)
        => _admin.PatchAsJsonAsync($"/api/v1/admin/orders/{id}/status", new { status });

    private static IEnumerable<int> Ids(JsonElement page) => page.GetProperty("data").EnumerateArray()
        .Select(o => OrderNumber.TryParse(o.GetProperty("id").GetString(), out var id) ? id : 0);

    /// <summary>Plays the second admin: changes the row after it was read but before it is saved.</summary>
    private sealed class CancelJustBeforeSave(int orderId) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            await eventData.Context!.Database.ExecuteSqlAsync(
                $"UPDATE [Orders] SET [Status] = 'cancelled' WHERE [Id] = {orderId}", ct);
            return result;
        }
    }
}
