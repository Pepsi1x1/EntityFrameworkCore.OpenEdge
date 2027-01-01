namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core NorthwindAggregateOperatorsQuery specifications on OpenEdge.</summary>
public sealed class NorthwindAggregateOperatorsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.NorthwindAggregateOperatorsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
