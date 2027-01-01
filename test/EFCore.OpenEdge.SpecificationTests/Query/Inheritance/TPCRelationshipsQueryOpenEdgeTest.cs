using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCRelationshipsQuery specifications on OpenEdge.</summary>
public sealed class TPCRelationshipsQueryOpenEdgeTest(OpenEdgeTPCRelationshipsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCRelationshipsQueryTestBase<OpenEdgeTPCRelationshipsQueryFixture>(fixture);
