using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsSharedTypeQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsSharedTypeQueryOpenEdgeTest(OpenEdgeComplexNavigationsSharedTypeQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsSharedTypeQueryRelationalTestBase<OpenEdgeComplexNavigationsSharedTypeQueryFixture>(fixture);
