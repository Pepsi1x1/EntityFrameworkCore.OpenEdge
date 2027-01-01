namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core Warnings specifications on OpenEdge.</summary>
public sealed class WarningsOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.WarningsTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
