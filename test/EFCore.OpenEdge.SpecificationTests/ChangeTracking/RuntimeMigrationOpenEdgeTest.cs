using System.Collections.Generic;
using System.Data.Common;
using System.Data.Odbc;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core RuntimeMigration specifications on OpenEdge.</summary>
public sealed class RuntimeMigrationOpenEdgeTest(OpenEdgeRuntimeMigrationFixture fixture)
    : RuntimeMigrationTestBase<OpenEdgeRuntimeMigrationFixture>(fixture)
{
    protected override System.Reflection.Assembly ProviderAssembly => typeof(RuntimeMigrationOpenEdgeTest).Assembly;

    protected override List<string> GetTableNames(DbConnection connection)
    {
        // The database is shared by multiple fixtures, each with its own SQL owner.
        OpenEdgeTestStore store = (OpenEdgeTestStore)base.Fixture.TestStore;
        using OdbcCommand command = ((OdbcConnection)connection).CreateCommand();
        command.CommandText = "SELECT tbl FROM SYSPROGRESS.SYSTABLES WHERE owner = ? AND tbltype = 'T' AND tbl <> ?";
        command.Parameters.Add("owner", OdbcType.VarChar, 32).Value = store.SchemaName;
        command.Parameters.Add("history", OdbcType.VarChar, 32).Value = HistoryRepository.DefaultTableName;

        using OdbcDataReader reader = command.ExecuteReader();
        List<string> tables = new List<string>();
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
