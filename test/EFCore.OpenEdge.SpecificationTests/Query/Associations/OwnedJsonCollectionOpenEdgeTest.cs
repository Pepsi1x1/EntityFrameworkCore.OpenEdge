using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedJsonCollection specifications on OpenEdge.</summary>
public sealed class OwnedJsonCollectionOpenEdgeTest(OpenEdgeOwnedJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonCollectionRelationalTestBase<OpenEdgeOwnedJsonFixture>(fixture, output);
