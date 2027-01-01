using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsQueryOpenEdgeTest(OpenEdgeComplexNavigationsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsQueryRelationalTestBase<OpenEdgeComplexNavigationsQueryFixture>(fixture);
