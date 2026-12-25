using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kunuz.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AdminApiTests(ApiFixture fixture)
{
    private readonly HttpClient _admin = fixture.Api.CreateAdminClient();

    // ---- Login and seeding ----

    [Fact]
    public async Task Login_returns_a_token_that_opens_admin_routes()
    {
        var client = fixture.Api.CreateClient();
        var data = await (await LoginAsync(client, ApiFixture.AdminUsername, ApiFixture.AdminPassword)).DataAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("token").GetString());

        // 404 rather than 401: the token was accepted.
        await (await client.DeleteAsync($"/api/v1/admin/products/{Guid.NewGuid()}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_look_identical()
    {
        var client = fixture.Api.CreateClient();
        var wrongPassword = await LoginAsync(client, ApiFixture.AdminUsername, "wrong password");
        var unknownUser = await LoginAsync(client, "nobody", ApiFixture.AdminPassword);

        await wrongPassword.AssertErrorAsync(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        Assert.Equal(await wrongPassword.Content.ReadAsStringAsync(), await unknownUser.Content.ReadAsStringAsync());
        await (await LoginAsync(client, ApiFixture.AdminUsername, new string('x', 200)))
            .AssertErrorAsync(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Restarting_with_a_different_password_does_not_touch_the_existing_admin()
    {
        await using var restarted = ApiFixture.CreateApi(fixture.ConnectionString,
            ("ADMIN_USERNAME", ApiFixture.AdminUsername), ("ADMIN_PASSWORD", "a completely new one"));
        var client = restarted.CreateClient();

        await (await LoginAsync(client, ApiFixture.AdminUsername, ApiFixture.AdminPassword)).DataAsync();
        await (await LoginAsync(client, ApiFixture.AdminUsername, "a completely new one"))
            .AssertErrorAsync(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        await fixture.UseDbAsync(async db =>
        {
            var admin = await db.AdminUsers.SingleAsync(u => u.Username == ApiFixture.AdminUsername);
            Assert.StartsWith("$2", admin.PasswordHash);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void Startup_refuses_to_create_an_admin_with_a_weak_password(string password)
    {
        using var api = ApiFixture.CreateApi(fixture.ConnectionString, ("ADMIN_USERNAME", "newcomer"), ("ADMIN_PASSWORD", password));
        Assert.Contains("ADMIN_PASSWORD", Assert.Throws<InvalidOperationException>(() => api.CreateClient()).Message);
    }

    // ---- Categories ----

    [Fact]
    public async Task Category_patch_changes_only_what_was_sent_and_null_clears_the_parent()
    {
        var parent = await fixture.AddCategoryAsync("مفروشات");
        var created = await (await _admin.PostAsJsonAsync("/api/v1/admin/categories",
            new { name = "ستائر", icon = "Sofa", color = "#6D4AAE", parentCategoryId = parent.Id })).DataAsync(HttpStatusCode.Created);
        var path = $"categories/{created.GetProperty("id").GetString()}";

        var renamed = await (await PatchAsync(path, """{"name":"ستائر فاخرة"}""")).DataAsync();
        Assert.Equal("ستائر فاخرة", renamed.GetProperty("name").GetString());
        Assert.Equal("#6D4AAE", renamed.GetProperty("color").GetString());
        Assert.Equal(parent.Id, renamed.GetProperty("parentCategoryId").GetGuid());

        var topLevel = await (await PatchAsync(path, """{"parentCategoryId":null}""")).DataAsync();
        Assert.Equal(JsonValueKind.Null, topLevel.GetProperty("parentCategoryId").ValueKind);
        Assert.Equal("ستائر فاخرة", topLevel.GetProperty("name").GetString());

        await (await PatchAsync(path, """{"name":null}""")).AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Category_cycles_and_unknown_parents_are_rejected()
    {
        var a = await fixture.AddCategoryAsync("أ");
        var b = await fixture.AddCategoryAsync("ب", a.Id);
        var c = await fixture.AddCategoryAsync("ج", b.Id);

        foreach (var parent in new[] { a, b, c })
            await (await PatchAsync($"categories/{a.Id}", $$"""{"parentCategoryId":"{{parent.Id}}"}"""))
                .AssertErrorAsync(HttpStatusCode.BadRequest, "CATEGORY_CYCLE");
        await (await PatchAsync($"categories/{a.Id}", $$"""{"parentCategoryId":"{{Guid.NewGuid()}}"}"""))
            .AssertErrorAsync(HttpStatusCode.BadRequest, "CATEGORY_NOT_FOUND");

        // Moving sideways is still fine.
        await (await PatchAsync($"categories/{c.Id}", $$"""{"parentCategoryId":"{{a.Id}}"}""")).DataAsync();
    }

    [Fact]
    public async Task Category_delete_is_blocked_by_products_and_subcategories()
    {
        var parent = await fixture.AddCategoryAsync();
        var child = await fixture.AddCategoryAsync(parentId: parent.Id);
        await fixture.AddProductsAsync(TestData.Product(child.Id));

        await (await DeleteAsync($"categories/{parent.Id}")).AssertErrorAsync(HttpStatusCode.Conflict, "CATEGORY_HAS_SUBCATEGORIES");
        await (await DeleteAsync($"categories/{child.Id}")).AssertErrorAsync(HttpStatusCode.Conflict, "CATEGORY_IN_USE");
        await (await DeleteAsync($"categories/{Guid.NewGuid()}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Category_with_only_deleted_products_can_be_deleted_and_the_products_survive()
    {
        var category = await fixture.AddCategoryAsync();
        var product = TestData.Product(category.Id, variants: [ProductVariant.Create("المقاس", ["صغير"])]);
        await fixture.AddProductsAsync(product);
        await (await DeleteAsync($"products/{product.Id}")).DataAsync();

        await (await DeleteAsync($"categories/{category.Id}")).DataAsync();

        await fixture.UseDbAsync(async db =>
        {
            Assert.False(await db.Categories.AnyAsync(c => c.Id == category.Id));
            var kept = await db.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == product.Id);
            Assert.Null(kept.CategoryId);
            Assert.True(kept.IsDeleted);
            Assert.Equal("المقاس", kept.Variants.Single().Label);
        });
    }

    // ---- Products ----

    [Fact]
    public async Task Product_lifecycle_create_patch_delete()
    {
        var category = await fixture.AddCategoryAsync();
        var created = await (await _admin.PostAsJsonAsync("/api/v1/admin/products", new
        {
            categoryId = category.Id, name = "سجادة", price = 2100, oldPrice = 2500, desc = "وصف",
            images = new[] { "https://example.com/a.jpg" }, featured = true, inStock = true,
            variants = new[] { new { label = "المقاس", options = new[] { "صغير", "كبير" } } },
        })).DataAsync(HttpStatusCode.Created);
        var path = $"products/{created.GetProperty("id").GetString()}";

        // Ending a discount: null clears oldPrice and nothing else moves.
        var patched = await (await PatchAsync(path, """{"oldPrice":null}""")).DataAsync();
        Assert.Equal(JsonValueKind.Null, patched.GetProperty("oldPrice").ValueKind);
        foreach (var field in new[] { "name", "price", "desc", "images", "featured", "inStock", "variants", "categoryId" })
            Assert.True(JsonElement.DeepEquals(created.GetProperty(field), patched.GetProperty(field)), field);

        await (await PatchAsync(path, """{"inStock":false,"featured":false,"variants":[],"price":1800,"oldPrice":2100}""")).DataAsync();
        var stored = await (await fixture.Api.CreateClient().GetAsync($"/api/v1/{path}")).DataAsync();
        Assert.False(stored.GetProperty("inStock").GetBoolean());
        Assert.Equal((1800m, 2100m, 0), (stored.GetProperty("price").GetDecimal(),
            stored.GetProperty("oldPrice").GetDecimal(), stored.GetProperty("variants").GetArrayLength()));

        await (await DeleteAsync(path)).DataAsync();
        await (await fixture.Api.CreateClient().GetAsync($"/api/v1/{path}")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await PatchAsync(path, """{"price":1}""")).AssertErrorAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Invalid_products_are_rejected_and_a_failed_patch_changes_nothing()
    {
        var category = await fixture.AddCategoryAsync();
        var product = TestData.Product(category.Id, price: 100m);
        await fixture.AddProductsAsync(product);
        var path = $"products/{product.Id}";

        (string Body, string Code)[] cases =
        [
            ("""{"name":"changed","oldPrice":50}""", "VALIDATION_ERROR"),
            ("""{"price":null}""", "VALIDATION_ERROR"),
            ("""{"name":null}""", "VALIDATION_ERROR"),
            ("""{"images":["data:image/png;base64,AAAA"]}""", "VALIDATION_ERROR"),
            ("""{"images":[null]}""", "VALIDATION_ERROR"),
            ("""{"variants":[null]}""", "VALIDATION_ERROR"),
            ("""{"variants":[{"label":"المقاس"}]}""", "VALIDATION_ERROR"),
            ($$"""{"name":"changed","categoryId":"{{Guid.NewGuid()}}"}""", "CATEGORY_NOT_FOUND"),
        ];
        foreach (var (body, code) in cases)
            await (await PatchAsync(path, body)).AssertErrorAsync(HttpStatusCode.BadRequest, code);
        await (await _admin.PostAsJsonAsync("/api/v1/admin/products", new { name = "بدون قسم", price = 5 }))
            .AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var stored = await (await fixture.Api.CreateClient().GetAsync($"/api/v1/{path}")).DataAsync();
        Assert.Equal((product.Name, 100m), (stored.GetProperty("name").GetString(), stored.GetProperty("price").GetDecimal()));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password)
        => client.PostAsJsonAsync("/api/v1/admin/login", new { username, password });

    private Task<HttpResponseMessage> PatchAsync(string path, string json)
        => _admin.PatchAsync($"/api/v1/admin/{path}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

    private Task<HttpResponseMessage> DeleteAsync(string path) => _admin.DeleteAsync($"/api/v1/admin/{path}");
}
