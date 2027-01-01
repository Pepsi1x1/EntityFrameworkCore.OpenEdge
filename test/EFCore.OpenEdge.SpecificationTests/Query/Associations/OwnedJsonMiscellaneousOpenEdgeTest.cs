using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core OwnedJsonMiscellaneous specifications on OpenEdge.</summary>
public sealed class OwnedJsonMiscellaneousOpenEdgeTest(OpenEdgeOwnedJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonMiscellaneousRelationalTestBase<OpenEdgeOwnedJsonFixture>(fixture, output);
