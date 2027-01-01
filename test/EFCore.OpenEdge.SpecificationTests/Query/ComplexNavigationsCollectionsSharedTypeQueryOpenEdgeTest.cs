using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsCollectionsSharedTypeQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsCollectionsSharedTypeQueryOpenEdgeTest(OpenEdgeComplexNavigationsSharedTypeQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsCollectionsSharedTypeQueryRelationalTestBase<OpenEdgeComplexNavigationsSharedTypeQueryFixture>(fixture);
