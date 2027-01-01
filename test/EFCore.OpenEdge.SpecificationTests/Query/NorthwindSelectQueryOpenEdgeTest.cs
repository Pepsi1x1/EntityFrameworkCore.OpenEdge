namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSelectQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSelectQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindSelectQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
