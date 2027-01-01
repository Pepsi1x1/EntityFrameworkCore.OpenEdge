using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexTableSplittingProjection specifications on OpenEdge.</summary>
public sealed class ComplexTableSplittingProjectionOpenEdgeTest(OpenEdgeComplexTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplitting.ComplexTableSplittingProjectionRelationalTestBase<OpenEdgeComplexTableSplittingFixture>(fixture, output);
