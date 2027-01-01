using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexTableSplittingMiscellaneous specifications on OpenEdge.</summary>
public sealed class ComplexTableSplittingMiscellaneousOpenEdgeTest(OpenEdgeComplexTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplitting.ComplexTableSplittingMiscellaneousRelationalTestBase<OpenEdgeComplexTableSplittingFixture>(fixture, output);
