namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindJoinQuery specifications on OpenEdge.</summary>
public sealed class NorthwindJoinQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindJoinQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
