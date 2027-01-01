using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedJsonPrimitiveCollection specifications on OpenEdge.</summary>
public sealed class OwnedJsonPrimitiveCollectionOpenEdgeTest(OpenEdgeOwnedJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonPrimitiveCollectionRelationalTestBase<OpenEdgeOwnedJsonFixture>(fixture, output);
