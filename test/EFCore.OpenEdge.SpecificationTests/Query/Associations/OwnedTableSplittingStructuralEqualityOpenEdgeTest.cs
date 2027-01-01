using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedTableSplittingStructuralEquality specifications on OpenEdge.</summary>
public sealed class OwnedTableSplittingStructuralEqualityOpenEdgeTest(OpenEdgeOwnedTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingStructuralEqualityRelationalTestBase<OpenEdgeOwnedTableSplittingFixture>(fixture, output);
