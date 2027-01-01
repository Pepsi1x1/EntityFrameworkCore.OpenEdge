using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsCollectionsQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsCollectionsQueryOpenEdgeTest(OpenEdgeComplexNavigationsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsCollectionsQueryRelationalTestBase<OpenEdgeComplexNavigationsQueryFixture>(fixture);
