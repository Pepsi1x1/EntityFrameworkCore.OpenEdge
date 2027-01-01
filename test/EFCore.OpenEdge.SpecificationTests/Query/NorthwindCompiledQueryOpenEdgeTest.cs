namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindCompiledQuery specifications on OpenEdge.</summary>
public sealed class NorthwindCompiledQueryOpenEdgeTest(OpenEdgeNorthwindKeylessQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindCompiledQueryTestBase<OpenEdgeNorthwindKeylessQueryFixture>(fixture);
