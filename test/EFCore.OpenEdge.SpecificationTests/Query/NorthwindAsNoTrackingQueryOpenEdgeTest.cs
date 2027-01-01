namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindAsNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindAsNoTrackingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindAsNoTrackingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
