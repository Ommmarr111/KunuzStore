using Kunuz.Domain.Entities;

namespace Kunuz.Application.Catalog;

public sealed record CategoryDto(Guid Id, string Name, string Icon, string Color, Guid? ParentCategoryId);

public sealed record ProductVariantDto(string Label, IReadOnlyList<string> Options);

public sealed record ProductDto(Guid Id, Guid? CategoryId, string Name, decimal Price, decimal? OldPrice,
    string Desc, IReadOnlyList<string> Images, bool Featured, bool InStock, IReadOnlyList<ProductVariantDto> Variants)
{
    public static ProductDto From(Product p) => new(p.Id, p.CategoryId, p.Name, p.Price, p.OldPrice,
        p.Description, p.Images, p.Featured, p.InStock,
        [.. p.Variants.Select(v => new ProductVariantDto(v.Label, v.Options))]);
}

public sealed record ProductFilter(Guid? CategoryId, string? Search, bool? Featured);
