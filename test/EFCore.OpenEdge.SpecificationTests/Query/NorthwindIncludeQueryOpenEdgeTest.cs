namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindIncludeQuery specifications on OpenEdge.</summary>
public sealed class NorthwindIncludeQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindIncludeQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
