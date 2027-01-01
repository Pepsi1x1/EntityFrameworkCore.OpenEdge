using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.Infrastructure;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Creates EF's Transaction model in a dedicated OpenEdge schema.</summary>
public sealed class OpenEdgeTransactionFixture : Microsoft.EntityFrameworkCore.TransactionTestBase<OpenEdgeTransactionFixture>.TransactionFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        // EF's ambient transaction tests assert the logged diagnostic for non-enlisting providers.
        => base.AddOptions(builder).ConfigureWarnings(warnings => warnings.Log(RelationalEventId.AmbientTransactionWarning));

    /// <inheritdoc />
    public override async Task ReseedAsync()
    {
        // The transaction tests change only data. Keep the schema created during fixture initialization.
        await using PoolableDbContext context = base.CreateContext();
        await TransactionOpenEdgeTest.RemoveRowsAsync(context);
        await base.SeedAsync(context);
    }
}
