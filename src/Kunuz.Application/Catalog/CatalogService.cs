using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Catalog;

public sealed class CatalogService(IKunuzDbContext db)
{
    public async Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync(CancellationToken ct)
        => await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Icon, c.Color, c.ParentCategoryId))
            .ToListAsync(ct);

    public async Task<PagedResult<ProductDto>> ListProductsAsync(
        ProductFilter filter, PageRequest page, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking();

        // A parent category also shows what is filed under its subcategories, at any depth.
        if (filter.CategoryId is { } categoryId)
        {
            var categoryIds = await CategoryTree.SelfAndDescendantsAsync(db, categoryId, ct);
            query = query.Where(p => p.CategoryId != null && categoryIds.Contains(p.CategoryId.Value));
        }

        if (filter.Featured is { } featured)
            query = query.Where(p => p.Featured == featured);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
        }

        var total = await query.CountAsync(ct);
        var products = await query
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .Skip(page.Skip).Take(page.Limit)
            .ToListAsync(ct);

        return new PagedResult<ProductDto>([.. products.Select(ProductDto.From)], total, page.Page, page.Limit);
    }

    public async Task<ProductDto> GetProductAsync(Guid id, CancellationToken ct)
        => await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct) is { } product
            ? ProductDto.From(product)
            : throw new NotFoundException("Product was not found.");
}
