namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindChangeTrackingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindChangeTrackingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindChangeTrackingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
