using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsCollectionsSplitSharedTypeQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsCollectionsSplitSharedTypeQueryOpenEdgeTest(OpenEdgeComplexNavigationsSharedTypeQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsCollectionsSplitSharedTypeQueryRelationalTestBase<OpenEdgeComplexNavigationsSharedTypeQueryFixture>(fixture);
