using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core GearsOfWarFromSqlQuery specifications on OpenEdge.</summary>
public sealed class GearsOfWarFromSqlQueryOpenEdgeTest(OpenEdgeGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.GearsOfWarFromSqlQueryTestBase<OpenEdgeGearsOfWarQueryFixture>(fixture);
