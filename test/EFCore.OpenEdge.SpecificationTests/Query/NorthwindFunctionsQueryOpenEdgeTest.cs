namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindFunctionsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindFunctionsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindFunctionsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
