using Kunuz.Application.Common.Models;
using Kunuz.Domain.Entities;

namespace Kunuz.Application.Admin;

// Required fields are nullable so that a missing one reaches the domain rules and gets their specific message.

public sealed record CreateCategoryRequest(string? Name, string? Icon, string? Color, Guid? ParentCategoryId);

public sealed record UpdateCategoryRequest(Optional<string> Name, Optional<string> Icon, Optional<string> Color,
    Optional<Guid?> ParentCategoryId);

public sealed record VariantRequest(string? Label, IReadOnlyList<string>? Options)
{
    public ProductVariant ToVariant() => ProductVariant.Create(Label!, Options ?? []);
}

public sealed record CreateProductRequest(Guid? CategoryId, string? Name, decimal? Price, decimal? OldPrice,
    string? Desc, IReadOnlyList<string>? Images, IReadOnlyList<VariantRequest>? Variants,
    bool Featured = false, bool InStock = true);

public sealed record UpdateProductRequest(Optional<Guid> CategoryId, Optional<string> Name, Optional<decimal> Price,
    Optional<decimal?> OldPrice, Optional<string> Desc, Optional<IReadOnlyList<string>> Images,
    Optional<IReadOnlyList<VariantRequest>> Variants, Optional<bool> Featured, Optional<bool> InStock);

public sealed record DeletedDto(Guid Id);
