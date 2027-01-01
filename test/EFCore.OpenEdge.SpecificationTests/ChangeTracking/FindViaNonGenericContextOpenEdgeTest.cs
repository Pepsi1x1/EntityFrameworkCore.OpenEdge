using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs EF's primary key lookup tests using the NonGenericContext API.</summary>
public sealed class FindViaNonGenericContextOpenEdgeTest(OpenEdgeFindFixture fixture)
    : FindTestBase<OpenEdgeFindFixture>(fixture)
{
    protected override TestFinder Finder { get; } = new FindViaNonGenericContextFinder();
}
