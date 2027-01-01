namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindQueryTaggingQuery specifications on OpenEdge.</summary>
public sealed class NorthwindQueryTaggingQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindQueryTaggingQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
