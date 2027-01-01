namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindIncludeNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindIncludeNoTrackingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindIncludeNoTrackingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
