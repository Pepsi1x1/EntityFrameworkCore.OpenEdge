using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedTableSplittingProjection specifications on OpenEdge.</summary>
public sealed class OwnedTableSplittingProjectionOpenEdgeTest(OpenEdgeOwnedTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingProjectionRelationalTestBase<OpenEdgeOwnedTableSplittingFixture>(fixture, output);
