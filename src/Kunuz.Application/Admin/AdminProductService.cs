using Kunuz.Application.Catalog;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Admin;

public sealed class AdminProductService(IKunuzDbContext db, TimeProvider clock)
{
    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        var product = Product.Create(request.CategoryId ?? Guid.Empty, request.Name!, request.Desc,
            request.Price ?? 0, request.OldPrice, request.Featured, request.InStock,
            request.Images ?? [], ToVariants(request.Variants), clock.GetUtcNow().UtcDateTime);
        await EnsureCategoryExistsAsync(product.CategoryId!.Value, ct);

        db.Products.Add(product);
        await SaveAsync(ct);
        return ProductDto.From(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);

        if (request.CategoryId.HasValue)
        {
            product.MoveToCategory(request.CategoryId.Value);
            await EnsureCategoryExistsAsync(request.CategoryId.Value, ct);
        }
        if (request.Name.HasValue || request.Desc.HasValue)
            product.UpdateDetails(request.Name.Or(product.Name)!, request.Desc.Or(product.Description));
        if (request.Price.HasValue || request.OldPrice.HasValue)
            product.ChangePrice(request.Price.Or(product.Price), request.OldPrice.Or(product.OldPrice));
        if (request.Images.HasValue) product.ReplaceImages(request.Images.Value ?? []);
        if (request.Variants.HasValue) product.ReplaceVariants(ToVariants(request.Variants.Value));
        if (request.Featured.HasValue) product.SetFeatured(request.Featured.Value);
        if (request.InStock.HasValue) product.SetInStock(request.InStock.Value);

        await SaveAsync(ct);
        return ProductDto.From(product);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        (await FindAsync(id, ct)).Delete();
        await db.SaveChangesAsync(ct);
    }

    private static IEnumerable<ProductVariant> ToVariants(IReadOnlyList<VariantRequest>? variants)
        => (variants ?? []).Select(v => v?.ToVariant()
            ?? throw new DomainException("VALIDATION_ERROR", "variants cannot contain null."));

    private async Task<Product> FindAsync(Guid id, CancellationToken ct)
        => await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Product was not found.");

    private async Task EnsureCategoryExistsAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id, ct)) throw CategoryNotFound();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (db.IsForeignKeyViolation(e)) { throw CategoryNotFound(); }
    }

    private static DomainException CategoryNotFound() => new("CATEGORY_NOT_FOUND", "The category does not exist.");
}
