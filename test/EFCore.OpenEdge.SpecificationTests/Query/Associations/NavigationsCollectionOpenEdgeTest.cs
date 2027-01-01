using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core NavigationsCollection specifications on OpenEdge.</summary>
public sealed class NavigationsCollectionOpenEdgeTest(OpenEdgeNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsCollectionRelationalTestBase<OpenEdgeNavigationsFixture>(fixture, output);
