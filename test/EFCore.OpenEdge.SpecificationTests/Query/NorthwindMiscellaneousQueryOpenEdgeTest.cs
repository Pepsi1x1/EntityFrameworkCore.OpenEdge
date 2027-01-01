namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindMiscellaneousQuery specifications on OpenEdge.</summary>
public sealed class NorthwindMiscellaneousQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindMiscellaneousQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
