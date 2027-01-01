namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindEFPropertyIncludeQuery specifications on OpenEdge.</summary>
public sealed class NorthwindEFPropertyIncludeQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindEFPropertyIncludeQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
