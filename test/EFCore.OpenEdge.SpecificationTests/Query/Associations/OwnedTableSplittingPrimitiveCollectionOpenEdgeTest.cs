using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedTableSplittingPrimitiveCollection specifications on OpenEdge.</summary>
public sealed class OwnedTableSplittingPrimitiveCollectionOpenEdgeTest(OpenEdgeOwnedTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingPrimitiveCollectionRelationalTestBase<OpenEdgeOwnedTableSplittingFixture>(fixture, output);
