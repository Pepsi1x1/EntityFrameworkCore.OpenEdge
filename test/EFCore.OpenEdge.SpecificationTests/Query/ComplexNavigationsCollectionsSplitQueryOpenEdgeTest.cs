using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ComplexNavigationsCollectionsSplitQuery specifications on OpenEdge.</summary>
public sealed class ComplexNavigationsCollectionsSplitQueryOpenEdgeTest(OpenEdgeComplexNavigationsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsCollectionsSplitQueryRelationalTestBase<OpenEdgeComplexNavigationsQueryFixture>(fixture);
