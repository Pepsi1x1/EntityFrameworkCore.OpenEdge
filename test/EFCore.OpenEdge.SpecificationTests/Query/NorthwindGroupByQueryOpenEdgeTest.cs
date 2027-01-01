namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindGroupByQuery specifications on OpenEdge.</summary>
public sealed class NorthwindGroupByQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindGroupByQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
