using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexJsonStructuralEquality specifications on OpenEdge.</summary>
public sealed class ComplexJsonStructuralEqualityOpenEdgeTest(OpenEdgeComplexJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson.ComplexJsonStructuralEqualityRelationalTestBase<OpenEdgeComplexJsonFixture>(fixture, output);
