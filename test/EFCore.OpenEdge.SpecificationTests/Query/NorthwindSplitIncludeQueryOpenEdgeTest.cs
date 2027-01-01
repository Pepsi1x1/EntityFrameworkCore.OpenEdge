namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindSplitIncludeQuery specifications on OpenEdge.</summary>
public sealed class NorthwindSplitIncludeQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindSplitIncludeQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
