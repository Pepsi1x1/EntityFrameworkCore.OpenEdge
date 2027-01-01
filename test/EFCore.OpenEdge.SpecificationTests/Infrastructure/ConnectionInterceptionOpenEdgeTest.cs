using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises connection lifecycle events on normal and failed ODBC connections.</summary>
public sealed class ConnectionInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : ConnectionInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>
{
    protected override DbContextOptionsBuilder ConfigureProvider(DbContextOptionsBuilder optionsBuilder)
        => OpenEdgeTestHelpers.Instance.UseProviderOptions(optionsBuilder);

    protected override BadUniverseContext CreateBadUniverse(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseOpenEdge("Driver={OpenEdgeMissingDriverForFailureTest}");
        return new BadUniverseContext(optionsBuilder.Options);
    }
}
