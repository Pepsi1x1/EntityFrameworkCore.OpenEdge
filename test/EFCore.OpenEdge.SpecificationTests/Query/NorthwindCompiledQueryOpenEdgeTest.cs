namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindCompiledQuery specifications on OpenEdge.</summary>
public sealed class NorthwindCompiledQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindCompiledQueryTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
