using System;
using System.Collections.Generic;
using System.Data.Odbc;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update;

/// <summary>Checks committed and rolled-back bulk cascades through independent OpenEdge sessions.</summary>
[Collection("OpenEdge database")]
public sealed class BulkDeleteCascadeTests : OpenEdgeTestBase
{
    /// <summary>Only the original matches are removed, including every child of each selected parent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeletesOnlyCapturedParentsAsync(bool asynchronous)
        => this.CheckCascadeAsync(asynchronous, blocked: false);

    /// <summary>A restrictive foreign key on the parent rolls back an already completed child delete.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RestoresDeletedChildrenWhenParentIsBlockedAsync(bool asynchronous)
        => this.CheckCascadeAsync(asynchronous, blocked: true);

    private async Task CheckCascadeAsync(bool asynchronous, bool blocked)
    {
        string suffix = Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();
        string owner = $"EFBULK_{suffix}";
        Stack<string> created = new Stack<string>();
        using OdbcConnection setup = new OdbcConnection(base.ConnectionString);
        setup.Open();
        try
        {
            CreateTables(setup, owner, created);
            Seed(setup, owner, blocked);
            List<(string Sql, int Count)> completed = [];
            await using (DbContext context = this.CreateContext(owner, completed))
            {
                Assert.Null(context.Database.CurrentTransaction);
                if (blocked)
                {
                    OdbcException error = await Assert.ThrowsAsync<OdbcException>(() => DeleteAsync(context, asynchronous));
                    Assert.Contains("17147", error.Message);
                }
                else
                {
                    int deleted = await DeleteAsync(context, asynchronous);
                    Assert.Equal(2, deleted);
                }

                Assert.Null(context.Database.CurrentTransaction);
            }

            // CommandExecuted is raised after the driver has reported the actual row count.
            Assert.Equal(blocked ? 1 : 2, completed.Count);
            Assert.StartsWith($"DELETE FROM \"{owner}\".\"Children\"", completed[0].Sql);
            Assert.Equal(3, completed[0].Count);
            if (!blocked)
            {
                Assert.StartsWith($"DELETE FROM \"{owner}\".\"Parents\"", completed[1].Sql);
                Assert.Equal(2, completed[1].Count);
            }

            using OdbcConnection observer = new OdbcConnection(base.ConnectionString);
            observer.Open();
            int[] parents = ReadIds(observer, owner, "Parents");
            int[] children = ReadIds(observer, owner, "Children");
            int[] blockers = ReadIds(observer, owner, "Blockers");
            Assert.Equal(blocked ? new[] { 1, 2, 3, 4 } : new[] { 1, 2 }, parents);
            Assert.Equal(blocked ? new[] { 11, 21, 31, 32, 41 } : new[] { 11, 21 }, children);
            Assert.Equal(blocked ? new[] { 51 } : Array.Empty<int>(), blockers);
        }
        finally
        {
            DropTables(setup, created);
        }
    }

    private DbContext CreateContext(string owner, List<(string Sql, int Count)> completed)
    {
        DbContextOptionsBuilder options = new DbContextOptionsBuilder().UseOpenEdge(base.ConnectionString, owner);
        using DbContext modelContext = new DbContext(options.Options);
        ConventionSet conventions = ConventionSet.CreateConventionSet(modelContext);
        ModelBuilder model = new ModelBuilder(conventions);
        EntityTypeBuilder parents = model.Entity("Parents").ToTable("Parents", owner);
        parents.Property<int>("Id");
        parents.HasKey("Id");
        EntityTypeBuilder children = model.Entity("Children").ToTable("Children", owner);
        children.Property<int>("Id");
        children.Property<int>("ParentId");
        children.Property<int>("Flag");
        children.HasKey("Id");
        IMutableForeignKey relationship = children.HasOne("Parents", null).WithMany().HasForeignKey("ParentId")
            .OnDelete(DeleteBehavior.ClientCascade).Metadata;
        relationship.UseOpenEdgeBulkDeleteCascade();
        IModel finalized = model.FinalizeModel();
        options.UseModel(finalized).LogTo((eventId, _) => eventId == RelationalEventId.CommandExecuted, data =>
        {
            if (data is CommandExecutedEventData { Result: int rows } command)
            {
                completed.Add((command.Command.CommandText, rows));
            }
        });
        return new DbContext(options.Options);
    }

    private static async Task<int> DeleteAsync(DbContext context, bool asynchronous)
    {
        int threshold = 1;
        IQueryable<Dictionary<string, object>> children = context.Set<Dictionary<string, object>>("Children");
        IQueryable<Dictionary<string, object>> selected = context.Set<Dictionary<string, object>>("Parents")
            .Where(parent => EF.Property<int>(parent, "Id") > threshold
                && children.Any(child => EF.Property<int>(child, "ParentId") == EF.Property<int>(parent, "Id")
                    && EF.Property<int>(child, "Flag") == 1));
        return asynchronous ? await selected.ExecuteDeleteAsync() : selected.ExecuteDelete();
    }

    private static void CreateTables(OdbcConnection connection, string owner, Stack<string> created)
    {
        string parents = $"\"{owner}\".\"Parents\"";
        Execute(connection, $"CREATE TABLE {parents} (\"Id\" INTEGER NOT NULL PRIMARY KEY)");
        created.Push(parents);
        foreach (string name in new[] { "Children", "Blockers" })
        {
            string table = $"\"{owner}\".\"{name}\"";
            string flag = name == "Children" ? ", \"Flag\" INTEGER NOT NULL" : string.Empty;
            Execute(connection, $"""
                CREATE TABLE {table} ("Id" INTEGER NOT NULL PRIMARY KEY, "ParentId" INTEGER NOT NULL{flag},
                    FOREIGN KEY ("ParentId") REFERENCES {parents} ("Id"))
                """);
            created.Push(table);
        }
    }

    private static void Seed(OdbcConnection connection, string owner, bool blocked)
    {
        for (int id = 1; id <= 4; id++)
        {
            Execute(connection, $"INSERT INTO \"{owner}\".\"Parents\" VALUES ({id})");
        }

        // Parent 1 falls below the threshold, 2 has no qualifying children, and 3 has a nonmatching sibling.
        foreach (string row in new[] { "11, 1, 1", "21, 2, 0", "31, 3, 1", "32, 3, 0", "41, 4, 1" })
        {
            Execute(connection, $"INSERT INTO \"{owner}\".\"Children\" VALUES ({row})");
        }

        if (blocked)
        {
            Execute(connection, $"INSERT INTO \"{owner}\".\"Blockers\" VALUES (51, 4)");
        }
    }

    private static int[] ReadIds(OdbcConnection connection, string owner, string table)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT \"Id\" FROM \"{owner}\".\"{table}\" ORDER BY \"Id\"";
        using OdbcDataReader reader = command.ExecuteReader();
        List<int> ids = [];
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids.ToArray();
    }

    private static void DropTables(OdbcConnection connection, Stack<string> created)
    {
        List<Exception> failures = [];
        while (created.TryPop(out string table))
        {
            try
            {
                Execute(connection, $"DROP TABLE {table}");
            }
            catch (OdbcException error)
            {
                failures.Add(error);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException("Unable to remove the disposable bulk-delete tables.", failures);
        }
    }

    private static void Execute(OdbcConnection connection, string sql)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
