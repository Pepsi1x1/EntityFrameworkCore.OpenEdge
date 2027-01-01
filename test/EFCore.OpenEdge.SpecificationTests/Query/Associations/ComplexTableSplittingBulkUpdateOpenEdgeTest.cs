using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexTableSplittingBulkUpdate specifications on OpenEdge.</summary>
public sealed class ComplexTableSplittingBulkUpdateOpenEdgeTest(OpenEdgeComplexTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplitting.ComplexTableSplittingBulkUpdateRelationalTestBase<OpenEdgeComplexTableSplittingFixture>(fixture, output);
