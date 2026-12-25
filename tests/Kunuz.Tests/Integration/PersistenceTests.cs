using System.Collections.Concurrent;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class PersistenceTests(ApiFixture fixture)
{
    [Fact]
    public async Task Migrations_match_the_model()
        => await fixture.UseDbAsync(db =>
        {
            Assert.False(db.Database.HasPendingModelChanges());
            return Task.CompletedTask;
        });

    [Fact]
    public async Task Product_round_trips_arabic_images_and_variants_through_json()
    {
        var product = await AddProductAsync(ProductVariant.Create("المقاس", ["صغير", "كبير"]));

        await fixture.UseDbAsync(async db =>
        {
            var loaded = await db.Products.SingleAsync(p => p.Id == product.Id);
            Assert.Equal("سجادة صالون تركية", loaded.Name);
            Assert.Equal(["https://example.com/a.jpg", "https://example.com/b.jpg"], loaded.Images);
            Assert.Equal("المقاس", loaded.Variants.Single().Label);
            Assert.Equal(["صغير", "كبير"], loaded.Variants.Single().Options);

            loaded.ReplaceImages(["https://example.com/c.jpg"]);
            loaded.ReplaceVariants([ProductVariant.Create("اللون", ["بني"])]);
            await db.SaveChangesAsync();
        });

        await fixture.UseDbAsync(async db =>
        {
            var updated = await db.Products.SingleAsync(p => p.Id == product.Id);
            Assert.Equal(["https://example.com/c.jpg"], updated.Images);
            Assert.Equal(["بني"], updated.Variants.Single().Options);
        });
    }

    [Fact]
    public async Task Concurrent_orders_get_unique_sequential_numbers()
    {
        var product = await AddProductAsync();
        var ids = new ConcurrentBag<int>();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => fixture.UseDbAsync(async db =>
        {
            var order = TestData.Order(OrderItem.FromProduct(product, 1, null));
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            ids.Add(order.Id);
        })));

        Assert.Equal(20, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(id >= 1001));
    }

    [Fact]
    public async Task Order_stores_status_keys_and_utc_dates_and_survives_product_deletion()
    {
        var product = await AddProductAsync();
        var order = TestData.Order(OrderItem.FromProduct(product, 3, null));
        order.ChangeStatus(OrderStatus.Confirmed);

        await fixture.UseDbAsync(async db =>
        {
            db.Orders.Add(order);
            (await db.Products.SingleAsync(p => p.Id == product.Id)).Delete();
            await db.SaveChangesAsync();
        });

        await fixture.UseDbAsync(async db =>
        {
            Assert.False(await db.Products.AnyAsync(p => p.Id == product.Id));

            var loaded = await db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == order.Id);
            Assert.Equal((300m, OrderStatus.Confirmed, DateTimeKind.Utc),
                (loaded.Total, loaded.Status, loaded.CreatedAt.Kind));
            Assert.Equal(product.Name, loaded.Items.Single().Name);

            var stored = await db.Database
                .SqlQuery<string>($"SELECT [Status] AS [Value] FROM [Orders] WHERE [Id] = {order.Id}").SingleAsync();
            Assert.Equal("confirmed", stored);
        });
    }

    [Fact]
    public async Task Multiple_orders_without_an_idempotency_key_are_accepted()
    {
        var product = await AddProductAsync();
        var ids = new List<int>();

        // Separate saves: an unfiltered SQL Server unique index would reject the second NULL.
        for (var i = 0; i < 3; i++)
            await fixture.UseDbAsync(async db =>
            {
                var order = TestData.Order(OrderItem.FromProduct(product, 1, null));
                db.Orders.Add(order);
                await db.SaveChangesAsync();
                ids.Add(order.Id);
            });

        await fixture.UseDbAsync(async db => Assert.Equal(3,
            await db.Orders.CountAsync(o => ids.Contains(o.Id) && o.IdempotencyKey == null)));
    }

    [Fact]
    public async Task Duplicate_idempotency_keys_are_rejected()
    {
        var product = await AddProductAsync();
        Task SaveAsync() => fixture.UseDbAsync(async db =>
        {
            db.Orders.Add(TestData.Order("01012345678", "key-1", [OrderItem.FromProduct(product, 1, null)]));
            await db.SaveChangesAsync();
        });

        await SaveAsync();
        var error = await Assert.ThrowsAsync<DbUpdateException>(SaveAsync);
        Assert.Contains("IX_Orders_IdempotencyKey", error.InnerException!.Message);
    }

    [Fact]
    public async Task Only_a_deleted_product_can_have_a_null_category()
    {
        var product = await AddProductAsync();

        // Raw SQL bypasses the domain rules, so this exercises the CHECK constraint itself.
        await fixture.UseDbAsync(async db =>
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE [Products] SET [CategoryId] = NULL WHERE [Id] = {product.Id}"));
            Assert.Contains("CK_Products_LiveHasCategory", error.Message);

            Assert.Equal(1, await db.Database.ExecuteSqlAsync(
                $"UPDATE [Products] SET [CategoryId] = NULL, [IsDeleted] = 1 WHERE [Id] = {product.Id}"));
        });

        // Restoring it without a category must fail too.
        await fixture.UseDbAsync(async db =>
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE [Products] SET [IsDeleted] = 0 WHERE [Id] = {product.Id}"));
            Assert.Contains("CK_Products_LiveHasCategory", error.Message);
        });
    }

    [Fact]
    public async Task Database_blocks_deleting_a_category_with_products_or_subcategories()
    {
        var product = await AddProductAsync();
        var parent = Category.Create("مفروشات", "Sofa", "#6D4AAE");
        await fixture.UseDbAsync(async db =>
        {
            db.Categories.Add(parent);
            await db.SaveChangesAsync();
            db.Categories.Add(Category.Create("ستائر", "Sofa", "#6D4AAE", parent.Id));
            await db.SaveChangesAsync();
        });

        foreach (var id in new[] { product.CategoryId!.Value, parent.Id })
            await fixture.UseDbAsync(async db =>
            {
                db.Categories.Remove(await db.Categories.SingleAsync(c => c.Id == id));
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            });
    }

    private async Task<Product> AddProductAsync(params ProductVariant[] variants)
    {
        Product product = default!;
        await fixture.UseDbAsync(async db =>
        {
            var category = Category.Create("سجاد", "LayoutGrid", "#A6472E");
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            product = TestData.Product(category.Id, variants: variants);
            db.Products.Add(product);
            await db.SaveChangesAsync();
        });
        return product;
    }
}
