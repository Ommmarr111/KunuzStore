using Kunuz.Application.Catalog;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Entities;
using Kunuz.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Admin;

public sealed class AdminCategoryService(IKunuzDbContext db)
{
    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct)
    {
        var category = Category.Create(request.Name!, request.Icon!, request.Color!, request.ParentCategoryId);
        if (request.ParentCategoryId is { } parentId) await EnsureParentExistsAsync(parentId, ct);

        db.Categories.Add(category);
        await SaveAsync(ct);
        return ToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        category.Update(request.Name.Or(category.Name)!, request.Icon.Or(category.Icon)!, request.Color.Or(category.Color)!);

        if (request.ParentCategoryId.HasValue)
        {
            var parentId = request.ParentCategoryId.Value;
            category.SetParent(parentId);
            if (parentId is { } newParent)
            {
                await EnsureParentExistsAsync(newParent, ct);
                if ((await CategoryTree.SelfAndDescendantsAsync(db, id, ct)).Contains(newParent))
                    throw new DomainException("CATEGORY_CYCLE", "A category cannot be moved under its own subcategory.");
            }
        }

        await SaveAsync(ct);
        return ToDto(category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);

        if (await db.Categories.AnyAsync(c => c.ParentCategoryId == id, ct))
            throw new ConflictException("CATEGORY_HAS_SUBCATEGORIES", "Move or delete this category's subcategories first.");
        if (await db.Products.AnyAsync(p => p.CategoryId == id, ct))   // the query filter leaves only live products
            throw InUse();

        var deletedProducts = await db.Products.IgnoreQueryFilters()
            .Where(p => p.CategoryId == id && p.IsDeleted).ToListAsync(ct);
        foreach (var product in deletedProducts) product.DetachFromCategory();
        db.Categories.Remove(category);

        try
        {
            // One SaveChanges is one transaction: the products are detached and the category removed, or neither.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (db.IsForeignKeyViolation(e))
        {
            throw InUse();   // something was filed under it after the checks above
        }
    }

    private static ConflictException InUse() => new("CATEGORY_IN_USE", "This category still has products.");

    private async Task<Category> FindAsync(Guid id, CancellationToken ct)
        => await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Category was not found.");

    private async Task EnsureParentExistsAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id, ct)) throw ParentNotFound();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (db.IsForeignKeyViolation(e)) { throw ParentNotFound(); }
    }

    private static DomainException ParentNotFound() => new("CATEGORY_NOT_FOUND", "The parent category does not exist.");

    private static CategoryDto ToDto(Category c) => new(c.Id, c.Name, c.Icon, c.Color, c.ParentCategoryId);
}
