using Kunuz.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Application.Catalog;

public static class CategoryTree
{
    public static async Task<HashSet<Guid>> SelfAndDescendantsAsync(IKunuzDbContext db, Guid root, CancellationToken ct)
    {
        var links = await db.Categories.AsNoTracking()
            .Where(c => c.ParentCategoryId != null)
            .Select(c => new { c.Id, ParentId = c.ParentCategoryId!.Value })
            .ToListAsync(ct);
        return SelfAndDescendants(root, links.Select(l => (l.Id, l.ParentId)));
    }

    public static HashSet<Guid> SelfAndDescendants(Guid root, IEnumerable<(Guid Id, Guid ParentId)> links)
    {
        var children = links.ToLookup(l => l.ParentId, l => l.Id);
        var found = new HashSet<Guid> { root };
        var pending = new Queue<Guid>([root]);
        while (pending.TryDequeue(out var id))
            foreach (var child in children[id])
                if (found.Add(child)) pending.Enqueue(child);   // Add is false on a revisit, so this always ends
        return found;
    }
}
