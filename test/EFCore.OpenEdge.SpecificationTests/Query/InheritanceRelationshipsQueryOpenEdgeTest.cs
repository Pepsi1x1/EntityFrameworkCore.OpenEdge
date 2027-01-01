using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core InheritanceRelationshipsQuery specifications on OpenEdge.</summary>
public sealed class InheritanceRelationshipsQueryOpenEdgeTest(OpenEdgeInheritanceRelationshipsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.InheritanceRelationshipsQueryRelationalTestBase<OpenEdgeInheritanceRelationshipsQueryFixture>(fixture);
