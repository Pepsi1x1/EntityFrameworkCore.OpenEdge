using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexJsonPrimitiveCollection specifications on OpenEdge.</summary>
public sealed class ComplexJsonPrimitiveCollectionOpenEdgeTest(OpenEdgeComplexJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson.ComplexJsonPrimitiveCollectionRelationalTestBase<OpenEdgeComplexJsonFixture>(fixture, output);
