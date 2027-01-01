using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedJsonStructuralEquality specifications on OpenEdge.</summary>
public sealed class OwnedJsonStructuralEqualityOpenEdgeTest(OpenEdgeOwnedJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonStructuralEqualityRelationalTestBase<OpenEdgeOwnedJsonFixture>(fixture, output);
