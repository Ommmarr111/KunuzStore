using System.Net;
using System.Net.Http.Json;
using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class OrdersApiTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.Api.CreateClient();

    [Fact]
    public async Task Prices_names_labels_and_totals_come_from_the_database()
    {
        var product = await AddProductAsync(price: 2100.50m, withSizes: true);

        var order = await (await PostAsync(new
        {
            customer = Customer(),
            total = 1,
            status = "delivered",
            items = new[]
            {
                new { productId = product.Id, qty = 2, variantChoice = "كبير", variantLabel = "hacked", name = "hacked", price = 0.01 },
            },
        })).DataAsync(HttpStatusCode.Created);

        Assert.Equal(["id", "customer", "items", "total", "status", "createdAt"], order.EnumerateObject().Select(p => p.Name));
        Assert.Matches(@"^KZ-\d{4,}$", order.GetProperty("id").GetString());
        Assert.Equal(4201.00m, order.GetProperty("total").GetDecimal());
        Assert.Equal("new", order.GetProperty("status").GetString());
        Assert.EndsWith("Z", order.GetProperty("createdAt").GetString());
        var item = order.GetProperty("items")[0];
        Assert.Equal(product.Name, item.GetProperty("name").GetString());
        Assert.Equal(2100.50m, item.GetProperty("price").GetDecimal());
        Assert.Equal("المقاس", item.GetProperty("variantLabel").GetString());
        Assert.Equal("كبير", item.GetProperty("variantChoice").GetString());
    }

    [Fact]
    public async Task Two_variants_of_one_product_become_two_lines()
    {
        var product = await AddProductAsync(price: 100m, withSizes: true);

        var order = await (await PostAsync(Order(Line(product, 1, "صغير"), Line(product, 2, "كبير"))))
            .DataAsync(HttpStatusCode.Created);

        Assert.Equal(2, order.GetProperty("items").GetArrayLength());
        Assert.Equal(300m, order.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Unavailable_products_and_bad_variants_are_rejected_and_nothing_is_saved()
    {
        var good = await AddProductAsync();
        var sized = await AddProductAsync(withSizes: true);
        var soldOut = await AddProductAsync(inStock: false);
        var deleted = await AddProductAsync();
        await fixture.UseDbAsync(async db =>
        {
            (await db.Products.SingleAsync(p => p.Id == deleted.Id)).Delete();
            await db.SaveChangesAsync();
        });
        var before = await CountOrdersAsync();

        async Task AssertRejected(string code, object line)
            => await (await PostAsync(Order(Line(good), line))).AssertErrorAsync(HttpStatusCode.BadRequest, code);

        await AssertRejected("PRODUCT_NOT_FOUND", new { productId = Guid.NewGuid(), qty = 1 });
        await AssertRejected("PRODUCT_NOT_FOUND", Line(deleted));
        await AssertRejected("OUT_OF_STOCK", Line(soldOut));
        await AssertRejected("INVALID_VARIANT", Line(sized));
        await AssertRejected("INVALID_VARIANT", Line(sized, choice: "ضخم"));
        await AssertRejected("INVALID_VARIANT", Line(good, choice: "صغير"));
        await AssertRejected("VALIDATION_ERROR", new { productId = "p1", qty = 1 });

        Assert.Equal(before, await CountOrdersAsync());
    }

    [Fact]
    public async Task Repeating_an_idempotency_key_replays_the_original_order()
    {
        var product = await AddProductAsync(price: 100m);
        var key = Guid.NewGuid().ToString();
        var first = await (await PostAsync(Order(Line(product)), key)).DataAsync(HttpStatusCode.Created);

        // Even after a price change and selling out, the customer sees the order they placed.
        await fixture.UseDbAsync(async db =>
        {
            var current = await db.Products.SingleAsync(p => p.Id == product.Id);
            current.ChangePrice(999m, null);
            current.SetInStock(false);
            await db.SaveChangesAsync();
        });
        var second = await (await PostAsync(Order(Line(product)), key)).DataAsync(HttpStatusCode.OK);

        Assert.Equal(first.GetRawText(), second.GetRawText());
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_customer_or_cart_is_a_conflict()
    {
        var product = await AddProductAsync();
        var key = Guid.NewGuid().ToString();
        await (await PostAsync(Order(Line(product)), key)).DataAsync(HttpStatusCode.Created);

        await (await PostAsync(Order(Line(product, 2)), key))
            .AssertErrorAsync(HttpStatusCode.Conflict, "IDEMPOTENCY_KEY_REUSED");
        await (await PostAsync(new { customer = Customer("01198765432"), items = new[] { Line(product) } }, key))
            .AssertErrorAsync(HttpStatusCode.Conflict, "IDEMPOTENCY_KEY_REUSED");
    }

    [Fact]
    public async Task Concurrent_requests_with_one_key_create_a_single_order()
    {
        var product = await AddProductAsync();
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(Order(Line(product)), key)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var ids = await Task.WhenAll(responses.Select(async r =>
            (await r.DataAsync(r.StatusCode)).GetProperty("id").GetString()));
        Assert.Single(ids.Distinct());
        await fixture.UseDbAsync(async db =>
            Assert.Equal(1, await db.Orders.CountAsync(o => o.IdempotencyKey == key)));
    }

    /// <summary>Deterministic version of the race: the lookup misses, then the insert collides.</summary>
    [Fact]
    public async Task Only_the_idempotency_index_counts_as_a_duplicate_key()
    {
        var product = await AddProductAsync();
        var key = Guid.NewGuid().ToString();
        await (await PostAsync(Order(Line(product)), key)).DataAsync(HttpStatusCode.Created);

        await fixture.UseDbAsync(async db =>
        {
            db.Orders.Add(TestData.Order("01012345678", key, [OrderItem.FromProduct(product, 1, null)]));
            var duplicateKey = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.True(db.IsDuplicateIdempotencyKey(duplicateKey));
        });
        await fixture.UseDbAsync(async db =>
        {
            db.AdminUsers.AddRange(AdminUser.Create("same", "x"), AdminUser.Create("same", "x"));
            var otherIndex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.False(db.IsDuplicateIdempotencyKey(otherIndex));
        });
    }

    private static object Customer(string phone = "01012345678")
        => new { name = "أحمد محمد", phone, governorate = "القاهرة", address = "شارع التحرير", notes = "" };

    private static object Order(params object[] lines) => new { customer = Customer(), items = lines };

    private static object Line(Product product, int qty = 1, string? choice = null)
        => new { productId = product.Id, qty, variantChoice = choice };

    private async Task<HttpResponseMessage> PostAsync(object body, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = JsonContent.Create(body) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await _client.SendAsync(request);
    }

    private async Task<Product> AddProductAsync(decimal price = 100m, bool withSizes = false, bool inStock = true)
    {
        var category = await fixture.AddCategoryAsync();
        var product = TestData.Product(category.Id, price, inStock,
            withSizes ? [ProductVariant.Create("المقاس", ["صغير", "كبير"])] : null);
        await fixture.AddProductsAsync(product);
        return product;
    }

    private async Task<int> CountOrdersAsync()
    {
        var count = 0;
        await fixture.UseDbAsync(async db => count = await db.Orders.CountAsync());
        return count;
    }
}
