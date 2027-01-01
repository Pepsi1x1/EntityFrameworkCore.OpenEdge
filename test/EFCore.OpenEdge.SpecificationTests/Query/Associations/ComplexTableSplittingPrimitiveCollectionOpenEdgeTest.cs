using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexTableSplittingPrimitiveCollection specifications on OpenEdge.</summary>
public sealed class ComplexTableSplittingPrimitiveCollectionOpenEdgeTest(OpenEdgeComplexTableSplittingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplitting.ComplexTableSplittingPrimitiveCollectionRelationalTestBase<OpenEdgeComplexTableSplittingFixture>(fixture, output);
