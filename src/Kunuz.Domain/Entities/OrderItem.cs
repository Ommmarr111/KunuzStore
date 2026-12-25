using Kunuz.Domain.Common;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Domain.Entities;

/// <summary>An immutable snapshot of what was bought and at what price.</summary>
public class OrderItem
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Name { get; private set; } = default!;
    public decimal Price { get; private set; }
    public int Qty { get; private set; }
    public string? VariantLabel { get; private set; }
    public string? VariantChoice { get; private set; }

    private OrderItem() { }   // EF Core

    /// <summary>
    /// The only way to build a line. Name, price and variant label always come from the product,
    /// so client-supplied values have no way in.
    /// </summary>
    public static OrderItem FromProduct(Product product, int qty, string? variantChoice)
    {
        if (product.IsDeleted)
            throw new DomainException("PRODUCT_NOT_FOUND", "Product was not found.");
        if (!product.InStock)
            throw new DomainException("OUT_OF_STOCK", $"'{product.Name}' is out of stock.");
        if (qty <= 0)
            throw Guard.Invalid("qty must be greater than zero.");

        var variant = product.Variants.SingleOrDefault();
        variantChoice = string.IsNullOrWhiteSpace(variantChoice) ? null : variantChoice.Trim();

        if (variant is null && variantChoice is not null)
            throw new DomainException("INVALID_VARIANT", $"'{product.Name}' has no options to choose from.");
        if (variant is not null && (variantChoice is null || !variant.Options.Contains(variantChoice)))
            throw new DomainException("INVALID_VARIANT", $"Choose a valid '{variant.Label}' for '{product.Name}'.");

        return new OrderItem
        {
            ProductId = product.Id,
            Name = product.Name,
            Price = product.Price,
            Qty = qty,
            VariantLabel = variant?.Label,
            VariantChoice = variantChoice,
        };
    }
}
