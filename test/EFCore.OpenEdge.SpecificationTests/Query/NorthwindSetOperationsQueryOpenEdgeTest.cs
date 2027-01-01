namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSetOperationsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSetOperationsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindSetOperationsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
