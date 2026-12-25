using Kunuz.Domain.Entities;

namespace Kunuz.Tests;

internal static class TestData
{
    public static Product Product(Guid? categoryId = null, decimal price = 100m, bool inStock = true,
        IEnumerable<ProductVariant>? variants = null, string name = "سجادة صالون تركية",
        bool featured = false, DateTime? createdAt = null)
        => Kunuz.Domain.Entities.Product.Create(categoryId ?? Guid.NewGuid(), name, "وصف", price,
            oldPrice: null, featured, inStock, ["https://example.com/a.jpg", "https://example.com/b.jpg"],
            variants ?? [], createdAt ?? DateTime.UtcNow);

    public static Order Order(params OrderItem[] items) => Order("01012345678", items);

    public static Order Order(string phone, params OrderItem[] items) => Order(phone, null, items);

    public static Order Order(string phone, string? idempotencyKey, OrderItem[] items, DateTime? createdAt = null)
        => Kunuz.Domain.Entities.Order.Create("أحمد محمد", phone, "القاهرة", "شارع التحرير", null, items,
            idempotencyKey, createdAt ?? DateTime.UtcNow);
}
