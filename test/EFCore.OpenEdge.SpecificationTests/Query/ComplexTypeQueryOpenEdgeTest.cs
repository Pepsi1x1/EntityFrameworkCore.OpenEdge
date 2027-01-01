using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexTypeQuery specifications on OpenEdge.</summary>
public sealed class ComplexTypeQueryOpenEdgeTest(OpenEdgeComplexTypeQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexTypeQueryRelationalTestBase<OpenEdgeComplexTypeQueryFixture>(fixture);
