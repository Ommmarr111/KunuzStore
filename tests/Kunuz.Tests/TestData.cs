using Kunuz.Domain.Entities;

namespace Kunuz.Tests;

internal static class TestData
{
    public static Product Product(Guid? categoryId = null, decimal price = 100m, bool inStock = true,
        IEnumerable<ProductVariant>? variants = null)
        => Kunuz.Domain.Entities.Product.Create(categoryId ?? Guid.NewGuid(), "سجادة صالون تركية", "وصف", price,
            oldPrice: null, featured: false, inStock, ["https://example.com/a.jpg", "https://example.com/b.jpg"],
            variants ?? []);

    public static Order Order(params OrderItem[] items) => Order("01012345678", items);

    public static Order Order(string phone, params OrderItem[] items) => Order(phone, null, items);

    public static Order Order(string phone, string? idempotencyKey, OrderItem[] items)
        => Kunuz.Domain.Entities.Order.Create("أحمد محمد", phone, "القاهرة", "شارع التحرير", null, items,
            idempotencyKey, DateTime.UtcNow);
}
