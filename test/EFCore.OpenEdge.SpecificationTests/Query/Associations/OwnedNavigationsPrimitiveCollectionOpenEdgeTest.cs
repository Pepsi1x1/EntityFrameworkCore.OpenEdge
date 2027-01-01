using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedNavigationsPrimitiveCollection specifications on OpenEdge.</summary>
public sealed class OwnedNavigationsPrimitiveCollectionOpenEdgeTest(OpenEdgeOwnedNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsPrimitiveCollectionRelationalTestBase<OpenEdgeOwnedNavigationsFixture>(fixture, output);
