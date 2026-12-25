using System.Net;
using System.Text.Json;
using Kunuz.Domain.Entities;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class CatalogApiTests(ApiFixture fixture)
{
    private readonly HttpClient _client = fixture.Api.CreateClient();

    [Fact]
    public async Task Products_are_newest_first_and_paged_without_gaps_or_repeats()
    {
        var category = await fixture.AddCategoryAsync();
        var now = DateTime.UtcNow;
        // Two share a timestamp, so only the Id tiebreak keeps their order stable.
        await fixture.AddProductsAsync([.. new[] { 3, 1, 2, 2, 4 }.Select(age =>
            TestData.Product(category.Id, name: $"منتج {age}", createdAt: now.AddDays(-age)))]);

        var seen = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            var data = await GetAsync($"products?categoryId={category.Id}&page={page}&limit=2");
            Assert.Equal((5, page, 2), (data.GetProperty("total").GetInt32(),
                data.GetProperty("page").GetInt32(), data.GetProperty("pageSize").GetInt32()));
            seen.AddRange(Items(data).Select(p => p.GetProperty("id").GetString()!));
        }

        Assert.Equal(5, seen.Distinct().Count());
        var all = Items(await GetAsync($"products?categoryId={category.Id}")).ToList();
        Assert.Equal(seen, all.Select(p => p.GetProperty("id").GetString()));
        Assert.Equal(["منتج 1", "منتج 2", "منتج 2", "منتج 3", "منتج 4"], all.Select(p => p.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Products_filter_by_category_search_and_featured()
    {
        var parent = await fixture.AddCategoryAsync("مفروشات");
        var child = await fixture.AddCategoryAsync("ستائر", parent.Id);
        var deleted = TestData.Product(parent.Id, name: "محذوف");
        deleted.Delete();
        await fixture.AddProductsAsync(
            TestData.Product(parent.Id, name: "كنبة", featured: true),
            TestData.Product(child.Id, name: "ستارة 100% قطن"),
            deleted);

        Assert.Equal(2, await CountAsync($"categoryId={parent.Id}"));
        Assert.Equal(1, await CountAsync($"categoryId={child.Id}"));
        Assert.Equal(1, await CountAsync($"categoryId={parent.Id}&featured=true"));
        Assert.Equal(1, await CountAsync($"categoryId={parent.Id}&featured=false"));
        Assert.Equal(1, await CountAsync($"categoryId={parent.Id}&search={Uri.EscapeDataString(" ستارة ")}"));
        // Wildcards are matched literally.
        Assert.Equal(1, await CountAsync($"categoryId={parent.Id}&search=%25"));
        Assert.Equal(0, await CountAsync($"categoryId={parent.Id}&search=_"));
    }

    [Theory]
    [InlineData("page=0&limit=1000", 1, 50)]
    [InlineData("page=2147483647&limit=50", 42949672, 50)]
    public async Task Out_of_range_paging_is_clamped(string query, int page, int pageSize)
    {
        var data = await GetAsync($"products?{query}");
        Assert.Equal((page, pageSize), (data.GetProperty("page").GetInt32(), data.GetProperty("pageSize").GetInt32()));
    }

    [Fact]
    public async Task Product_detail_has_exactly_the_contract_fields()
    {
        var category = await fixture.AddCategoryAsync();
        var product = TestData.Product(category.Id, variants: [ProductVariant.Create("المقاس", ["صغير", "كبير"])]);
        await fixture.AddProductsAsync(product);

        var data = await GetAsync($"products/{product.Id}");

        Assert.Equal(["id", "categoryId", "name", "price", "oldPrice", "desc", "images", "featured", "inStock", "variants"],
            data.EnumerateObject().Select(p => p.Name));
        Assert.Equal("""[{"label":"المقاس","options":["صغير","كبير"]}]""", data.GetProperty("variants").GetRawText());
    }

    [Fact]
    public async Task Missing_deleted_and_malformed_products_are_404()
    {
        var category = await fixture.AddCategoryAsync();
        var deleted = TestData.Product(category.Id);
        deleted.Delete();
        await fixture.AddProductsAsync(deleted);

        foreach (var id in new[] { deleted.Id.ToString(), Guid.NewGuid().ToString(), "p1" })
            await (await _client.GetAsync($"/api/v1/products/{id}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Malformed_filters_are_400()
        => await (await _client.GetAsync("/api/v1/products?categoryId=cat-tools"))
            .AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

    [Fact]
    public async Task Categories_are_listed_with_their_parent()
    {
        var parent = await fixture.AddCategoryAsync("مفروشات");
        var child = await fixture.AddCategoryAsync("ستائر", parent.Id);

        var listed = (await GetAsync("categories")).EnumerateArray()
            .Single(c => c.GetProperty("id").GetGuid() == child.Id);

        Assert.Equal(["id", "name", "icon", "color", "parentCategoryId"], listed.EnumerateObject().Select(p => p.Name));
        Assert.Equal(parent.Id, listed.GetProperty("parentCategoryId").GetGuid());
    }

    private async Task<JsonElement> GetAsync(string path) => await (await _client.GetAsync($"/api/v1/{path}")).DataAsync();

    private async Task<int> CountAsync(string query)
    {
        var data = await GetAsync($"products?{query}");
        Assert.Equal(data.GetProperty("total").GetInt32(), Items(data).Count());
        return data.GetProperty("total").GetInt32();
    }

    private static IEnumerable<JsonElement> Items(JsonElement page) => page.GetProperty("data").EnumerateArray();
}
