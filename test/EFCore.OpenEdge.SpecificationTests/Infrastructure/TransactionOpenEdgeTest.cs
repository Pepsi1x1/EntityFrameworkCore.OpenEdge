using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises explicit and ambient transactions through the ODBC provider.</summary>
public sealed class TransactionOpenEdgeTest(OpenEdgeTransactionFixture fixture)
    : TransactionTestBase<OpenEdgeTransactionFixture>(fixture)
{
    protected override bool SnapshotSupported => false;

    protected override DbContext CreateContextWithConnectionString()
    {
        DbContextOptionsBuilder options = new DbContextOptionsBuilder();
        base.Fixture.AddOptions(options);
        options.UseOpenEdge(base.TestStore.ConnectionString);
        options.UseInternalServiceProvider(base.Fixture.ServiceProvider);
        return new DbContext(options.Options);
    }
}
