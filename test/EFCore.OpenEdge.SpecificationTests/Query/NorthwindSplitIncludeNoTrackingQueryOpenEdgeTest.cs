namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSplitIncludeNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSplitIncludeNoTrackingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindSplitIncludeNoTrackingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
