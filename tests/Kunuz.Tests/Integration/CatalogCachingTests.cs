using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class CatalogCachingTests(ApiFixture fixture)
{
    private readonly HttpClient _public = fixture.Api.CreateClient();
    private readonly HttpClient _admin = fixture.Api.CreateAdminClient();

    /// <summary>Raw SQL is invisible to the cache, so not seeing the change proves the answer was cached.</summary>
    [Fact]
    public async Task Reads_are_served_from_the_cache_and_searches_are_not()
    {
        var category = await fixture.AddCategoryAsync("قبل");
        var product = TestData.Product(category.Id, name: "قبل");
        await fixture.AddProductsAsync(product);
        await CategoryNameAsync(category.Id);
        await ProductsAsync(category.Id);

        await fixture.UseDbAsync(async db =>
        {
            await db.Database.ExecuteSqlAsync($"UPDATE [Categories] SET [Name] = N'بعد' WHERE [Id] = {category.Id}");
            await db.Database.ExecuteSqlAsync($"UPDATE [Products] SET [Name] = N'بعد' WHERE [Id] = {product.Id}");
        });

        Assert.Equal("قبل", await CategoryNameAsync(category.Id));
        Assert.Equal("قبل", Assert.Single(await ProductsAsync(category.Id)).GetProperty("name").GetString());
        Assert.Single(await ProductsAsync(category.Id, "&search=" + Uri.EscapeDataString("بعد")));
    }

    [Fact]
    public async Task Every_admin_product_change_is_visible_on_the_next_read()
    {
        var category = await fixture.AddCategoryAsync();
        Assert.Empty(await ProductsAsync(category.Id));

        var created = await (await _admin.PostAsJsonAsync("/api/v1/admin/products",
            new { categoryId = category.Id, name = "سجادة", price = 100 })).DataAsync(HttpStatusCode.Created);
        var path = $"/api/v1/admin/products/{created.GetProperty("id").GetString()}";
        Assert.Single(await ProductsAsync(category.Id));
        Assert.Empty(await ProductsAsync(category.Id, "&featured=true"));

        // One field at a time: each kind of change must be noticed on its own, including JSON-only ones.
        (string Field, string Json)[] changes =
        [
            ("price", "150"), ("inStock", "false"), ("featured", "true"), ("name", "\"جديد\""),
            ("images", """["https://example.com/new.jpg"]"""),
            ("variants", """[{"label":"المقاس","options":["صغير"]}]"""),
            ("variants", """[{"label":"المقاس","options":["كبير"]}]"""),
            ("variants", "[]"),
        ];
        foreach (var (field, json) in changes)
        {
            await (await PatchAsync(path, $$"""{"{{field}}":{{json}}}""")).DataAsync();
            var seen = Assert.Single(await ProductsAsync(category.Id)).GetProperty(field);
            Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(json).RootElement, seen), $"{field}: {seen}");
        }
        Assert.Single(await ProductsAsync(category.Id, "&featured=true"));

        await (await _admin.DeleteAsync(path)).DataAsync();
        Assert.Empty(await ProductsAsync(category.Id));
    }

    [Fact]
    public async Task Every_admin_category_change_is_visible_on_the_next_read()
    {
        var parent = await fixture.AddCategoryAsync("أم");
        await CategoryNameAsync(parent.Id);

        var created = await (await _admin.PostAsJsonAsync("/api/v1/admin/categories",
            new { name = "ابنة", icon = "Sofa", color = "#6D4AAE" })).DataAsync(HttpStatusCode.Created);
        var id = created.GetProperty("id").GetGuid();
        var path = $"/api/v1/admin/categories/{id}";
        Assert.Equal("ابنة", await CategoryNameAsync(id));

        await (await PatchAsync(path, """{"name":"معدلة"}""")).DataAsync();
        Assert.Equal("معدلة", await CategoryNameAsync(id));

        // Moving a category also changes which products its new parent lists.
        await fixture.AddProductsAsync(TestData.Product(id));
        Assert.Empty(await ProductsAsync(parent.Id));
        await (await PatchAsync(path, $$"""{"parentCategoryId":"{{parent.Id}}"}""")).DataAsync();
        var product = Assert.Single(await ProductsAsync(parent.Id));

        await (await _admin.DeleteAsync($"/api/v1/admin/products/{product.GetProperty("id").GetString()}")).DataAsync();
        await (await _admin.DeleteAsync(path)).DataAsync();
        Assert.Null(await CategoryNameAsync(id));
    }

    /// <summary>A stale page must never let someone order at an old price: orders read the database.</summary>
    [Fact]
    public async Task Orders_ignore_the_cache()
    {
        var product = TestData.Product((await fixture.AddCategoryAsync()).Id, price: 100m);
        await fixture.AddProductsAsync(product);
        await ProductsAsync(product.CategoryId!.Value);
        await fixture.UseDbAsync(db => db.Database.ExecuteSqlAsync($"UPDATE [Products] SET [Price] = 250 WHERE [Id] = {product.Id}"));

        var order = await (await _public.PostAsJsonAsync("/api/v1/orders", new
        {
            customer = new { name = "أحمد", phone = "01012345678", governorate = "القاهرة", address = "شارع التحرير" },
            items = new[] { new { productId = product.Id, qty = 1 } },
        })).DataAsync(HttpStatusCode.Created);

        Assert.Equal(250m, order.GetProperty("total").GetDecimal());
    }

    private async Task<List<JsonElement>> ProductsAsync(Guid categoryId, string extra = "")
        => [.. (await (await _public.GetAsync($"/api/v1/products?categoryId={categoryId}{extra}")).DataAsync())
            .GetProperty("data").EnumerateArray()];

    private async Task<string?> CategoryNameAsync(Guid id)
    {
        var match = (await (await _public.GetAsync("/api/v1/categories")).DataAsync()).EnumerateArray()
            .Where(c => c.GetProperty("id").GetGuid() == id).ToList();
        return match.Count == 0 ? null : match[0].GetProperty("name").GetString();
    }

    private Task<HttpResponseMessage> PatchAsync(string path, string json)
        => _admin.PatchAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
}
