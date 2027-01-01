using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTRelationshipsQuery specifications on OpenEdge.</summary>
public sealed class TPTRelationshipsQueryOpenEdgeTest(OpenEdgeTPTRelationshipsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTRelationshipsQueryTestBase<OpenEdgeTPTRelationshipsQueryFixture>(fixture);
