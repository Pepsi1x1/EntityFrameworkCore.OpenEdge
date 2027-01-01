namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindAsTrackingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindAsTrackingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindAsTrackingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
