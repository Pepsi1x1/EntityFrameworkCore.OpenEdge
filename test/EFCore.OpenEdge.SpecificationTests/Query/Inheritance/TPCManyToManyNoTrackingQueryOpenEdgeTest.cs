using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCManyToManyNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class TPCManyToManyNoTrackingQueryOpenEdgeTest(OpenEdgeTPCManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCManyToManyNoTrackingQueryRelationalTestBase<OpenEdgeTPCManyToManyQueryFixture>(fixture);
