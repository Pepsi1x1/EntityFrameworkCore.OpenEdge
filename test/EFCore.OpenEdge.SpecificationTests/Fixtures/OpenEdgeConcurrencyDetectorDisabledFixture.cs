using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Disables thread safety checks for EF's disabled concurrency detector specifications.</summary>
public sealed class OpenEdgeConcurrencyDetectorDisabledFixture
    : ConcurrencyDetectorTestBase<OpenEdgeConcurrencyDetectorDisabledFixture>.ConcurrencyDetectorFixtureBase
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder).EnableThreadSafetyChecks(enableChecks: false);
}
