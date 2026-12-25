using Kunuz.Application.Catalog;

namespace Kunuz.Tests.Application;

public class CategoryTreeTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();

    [Fact]
    public void Finds_descendants_at_every_depth()
    {
        (Guid, Guid)[] links = [(B, A), (C, B)];   // (child, parent)
        Assert.Equivalent(new[] { A, B, C }, CategoryTree.SelfAndDescendants(A, links), strict: true);
        Assert.Equivalent(new[] { C }, CategoryTree.SelfAndDescendants(C, links), strict: true);
        Assert.Equivalent(new[] { D }, CategoryTree.SelfAndDescendants(D, links), strict: true);
    }

    [Fact]
    public void Terminates_even_if_the_data_already_has_a_cycle()
        => Assert.Equal(2, CategoryTree.SelfAndDescendants(A, [(B, A), (A, B)]).Count);
}
