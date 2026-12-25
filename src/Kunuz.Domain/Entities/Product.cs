using Kunuz.Domain.Common;

namespace Kunuz.Domain.Entities;

public class Product
{
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 2000;
    public const int ImageUrlMaxLength = 500;

    private readonly List<string> _images = [];
    private readonly List<ProductVariant> _variants = [];

    public Guid Id { get; private set; }

    /// <summary>Null only once the product is soft-deleted and its category has been removed.</summary>
    public Guid? CategoryId { get; private set; }

    public string Name { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public decimal Price { get; private set; }
    public decimal? OldPrice { get; private set; }
    public bool Featured { get; private set; }
    public bool InStock { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = default!;

    public IReadOnlyList<string> Images => _images;
    public IReadOnlyList<ProductVariant> Variants => _variants;

    private Product() { }   // EF Core

    public static Product Create(Guid categoryId, string name, string? description, decimal price,
        decimal? oldPrice, bool featured, bool inStock,
        IEnumerable<string> images, IEnumerable<ProductVariant> variants, DateTime createdAtUtc)
    {
        var product = new Product { CreatedAt = createdAtUtc };
        product.MoveToCategory(categoryId);
        product.UpdateDetails(name, description);
        product.ChangePrice(price, oldPrice);
        product.SetFeatured(featured);
        product.SetInStock(inStock);
        product.ReplaceImages(images);
        product.ReplaceVariants(variants);
        return product;
    }

    public void MoveToCategory(Guid categoryId)
    {
        if (categoryId == Guid.Empty) throw Guard.Invalid("categoryId is required.");
        CategoryId = categoryId;
    }

    public void UpdateDetails(string name, string? description)
    {
        name = Guard.Required(name, NameMaxLength, "name");
        Description = Guard.Optional(description, DescriptionMaxLength, "desc") ?? string.Empty;
        Name = name;
    }

    public void ChangePrice(decimal price, decimal? oldPrice)
    {
        Guard.Money(price, "price");
        if (oldPrice is { } old && Guard.Money(old, "oldPrice") <= price)
            throw Guard.Invalid("oldPrice must be higher than price.");

        (Price, OldPrice) = (price, oldPrice);
    }

    public void SetFeatured(bool featured) => Featured = featured;

    public void SetInStock(bool inStock) => InStock = inStock;

    public void ReplaceImages(IEnumerable<string> images)
    {
        var urls = images.Select(i => Guard.Required(i, ImageUrlMaxLength, "image URL")).ToList();
        if (urls.Any(u => !Uri.TryCreate(u, UriKind.Absolute, out var uri)
                          || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
            throw Guard.Invalid("images must be hosted http(s) URLs.");

        _images.Clear();
        _images.AddRange(urls);
    }

    public void ReplaceVariants(IEnumerable<ProductVariant> variants)
    {
        var list = variants.ToList();
        // An order line carries a single variantChoice, so a second group could never be ordered.
        if (list.Count > 1) throw Guard.Invalid("A product can have at most one variant group.");

        _variants.Clear();
        _variants.AddRange(list);
    }

    public void Delete() => IsDeleted = true;

    /// <summary>Lets a category be removed when only soft-deleted products still point at it.</summary>
    public void DetachFromCategory()
    {
        if (!IsDeleted) throw Guard.Invalid("Only a deleted product can be left without a category.");
        CategoryId = null;
    }
}
