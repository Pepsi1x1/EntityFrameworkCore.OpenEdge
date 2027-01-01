using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedTableSplittingMiscellaneous specifications on OpenEdge.</summary>
public sealed class OwnedTableSplittingMiscellaneousOpenEdgeTest(OpenEdgeOwnedTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingMiscellaneousRelationalTestBase<OpenEdgeOwnedTableSplittingFixture>(fixture, output);
