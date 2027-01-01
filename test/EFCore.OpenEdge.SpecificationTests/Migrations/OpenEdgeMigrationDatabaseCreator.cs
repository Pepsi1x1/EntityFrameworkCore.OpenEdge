using System;
using System.Data.Odbc;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Gives the migration infrastructure fixture a database lifecycle inside its disposable SQL owner.</summary>
internal sealed class OpenEdgeMigrationDatabaseCreator(RelationalDatabaseCreatorDependencies dependencies)
    : RelationalDatabaseCreator(dependencies)
{
    private const string STORE_MARKER = "__EFTestStore";
    private readonly OpenEdgeTestSchema schema = GetSchema(dependencies.ContextOptions);

    /// <inheritdoc />
    public override bool EnsureDeleted()
    {
        // A parallel migration can leave idle ODBC sessions holding the old schema.
        // Retire them before opening a connection to drop and recreate these objects.
        OdbcConnection.ReleaseObjectPool();
        return base.EnsureDeleted();
    }

    /// <inheritdoc />
    public override Task<bool> EnsureDeletedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        OdbcConnection.ReleaseObjectPool();
        return base.EnsureDeletedAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override bool Exists()
        => this.ContainsObjects(includeMarker: true);

    /// <inheritdoc />
    public override bool HasTables()
        => this.ContainsObjects(includeMarker: false);

    /// <inheritdoc />
    public override void Create()
    {
        // OpenEdge has no independent empty schema object. A marker records creation
        // for other connections before the first migration creates its history table.
        string marker = base.Dependencies.SqlGenerationHelper.DelimitIdentifier(STORE_MARKER, this.schema.Name);
        this.WithConnection(connection =>
        {
            using OdbcCommand command = this.CreateCommand(connection);
            command.CommandText = $"CREATE TABLE {marker} (\"Id\" INTEGER NOT NULL)";
            command.ExecuteNonQuery();
        });
    }

    /// <inheritdoc />
    public override void Delete()
        => this.WithConnection(this.schema.Reset);

    private static OpenEdgeTestSchema GetSchema(IDbContextOptions options)
    {
        CoreOptionsExtension? core = options.FindExtension<CoreOptionsExtension>();
        OpenEdgeTestSchema? schema = core?.Interceptors?.OfType<OpenEdgeTestSchema>().SingleOrDefault();
        // Only the store's interceptor can supply the owner used by this connection.
        if (schema == null || !schema.Name.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Migration lifecycle operations require an isolated OpenEdge test owner.");
        }

        return schema;
    }

    private bool ContainsObjects(bool includeMarker)
    {
        bool found = false;
        this.WithConnection(connection =>
        {
            using OdbcCommand command = this.CreateCommand(connection);
            command.CommandText = includeMarker
                ? "SELECT TOP 1 1 FROM SYSPROGRESS.SYSTABLES WHERE owner = ? AND tbltype IN ('T', 'V')"
                : "SELECT TOP 1 1 FROM SYSPROGRESS.SYSTABLES WHERE owner = ? AND tbltype = 'T' AND tbl <> ?";
            command.Parameters.Add("owner", OdbcType.VarChar, 32).Value = this.schema.Name;
            if (!includeMarker)
            {
                command.Parameters.Add("marker", OdbcType.VarChar, 32).Value = STORE_MARKER;
            }

            found = command.ExecuteScalar() != null;
        });
        return found;
    }

    private OdbcCommand CreateCommand(OdbcConnection connection)
    {
        OdbcCommand command = connection.CreateCommand();
        command.Transaction = (OdbcTransaction?)base.Dependencies.Connection.CurrentTransaction?.GetDbTransaction();
        return command;
    }

    private void WithConnection(Action<OdbcConnection> action)
    {
        IRelationalConnection connection = base.Dependencies.Connection;
        connection.Open();
        try
        {
            OdbcConnection driver = (OdbcConnection)connection.DbConnection;
            OpenEdgeTestDatabase.CheckCatalog(driver);
            action(driver);
        }
        finally
        {
            connection.Close();
        }
    }
}
