using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs EF's primary key lookup tests using the Context API.</summary>
public sealed class FindViaContextOpenEdgeTest(OpenEdgeFindFixture fixture)
    : FindTestBase<OpenEdgeFindFixture>(fixture)
{
    protected override TestFinder Finder { get; } = new FindViaContextFinder();
}
