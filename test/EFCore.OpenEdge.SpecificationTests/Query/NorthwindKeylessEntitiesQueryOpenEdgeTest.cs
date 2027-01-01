namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindKeylessEntitiesQuery specifications on OpenEdge.</summary>
public sealed class NorthwindKeylessEntitiesQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindKeylessEntitiesQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
