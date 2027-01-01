using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core GearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class GearsOfWarQueryOpenEdgeTest(OpenEdgeGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.GearsOfWarQueryRelationalTestBase<OpenEdgeGearsOfWarQueryFixture>(fixture);
