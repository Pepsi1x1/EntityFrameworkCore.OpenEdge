using System.Data.Odbc;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Provides the OpenEdge store for the relational migration infrastructure tests.</summary>
public sealed class OpenEdgeMigrationsInfrastructureFixture : MigrationsInfrastructureFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory { get; } = new OpenEdgeMigrationStoreFactory();

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            // Retire the environment after the pooled contexts and store close,
            // so idle sessions cannot hold schema notifications for later DDL.
            OdbcConnection.ReleaseObjectPool();
        }
    }
}
