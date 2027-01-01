namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindStringIncludeQuery specifications on OpenEdge.</summary>
public sealed class NorthwindStringIncludeQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindStringIncludeQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
