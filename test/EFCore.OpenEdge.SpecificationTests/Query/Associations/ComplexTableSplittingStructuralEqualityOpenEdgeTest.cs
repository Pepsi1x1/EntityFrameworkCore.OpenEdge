using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexTableSplittingStructuralEquality specifications on OpenEdge.</summary>
public sealed class ComplexTableSplittingStructuralEqualityOpenEdgeTest(OpenEdgeComplexTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplitting.ComplexTableSplittingStructuralEqualityRelationalTestBase<OpenEdgeComplexTableSplittingFixture>(fixture, output);
