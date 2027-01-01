namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindNavigationsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindNavigationsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindNavigationsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
