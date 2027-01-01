using System;
using System.Collections.Generic;
using EFCore.OpenEdge.FunctionalTests.Integration;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks that an entity-based primary key stays attached to the same physical table across renames.</summary>
public sealed class OpenEdgeStablePrimaryKeyNameTests
{
    /// <summary>Both directions of the migration leave the initial constraint and index in place.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenamesOnlyTheTable(bool withJson)
    {
        using MigrationContext context = CreateContext();
        IModel before = Model(context, builder => AddEntity(builder, "Invoice", "Invoices", withJson));
        IModel after = Model(context, builder => AddEntity(builder, "Invoice", "Bills", withJson));
        Assert.Equal("PK_Invoice", PrimaryKey(before, "Invoices"));
        Assert.Equal("PK_Invoice", PrimaryKey(after, "Bills"));

        IMigrationsModelDiffer differ = context.GetService<IMigrationsModelDiffer>();
        IMigrationsSqlGenerator sql = context.GetService<IMigrationsSqlGenerator>();
        IReadOnlyList<MigrationOperation> initial = differ.GetDifferences(null, before.GetRelationalModel());
        Assert.Contains(sql.Generate(initial, before), command =>
            command.CommandText.Contains("CONSTRAINT \"PK_Invoice\" PRIMARY KEY", StringComparison.Ordinal));
        AssertRename(context, before, after, "Invoices", "Bills");
        AssertRename(context, after, before, "Bills", "Invoices");
    }

    /// <summary>A second entity can use the old table name without claiming the original primary key.</summary>
    [Fact]
    public void KeepsKeysDistinctWhenReusingATableName()
    {
        using MigrationContext context = CreateContext();
        IModel before = Model(context, builder => AddEntity(builder, "Invoice", "Bills"));
        IModel after = Model(context, builder =>
        {
            AddEntity(builder, "Invoice", "Bills");
            AddEntity(builder, "Balance", "Invoices");
        });

        CreateTableOperation operation = Assert.IsType<CreateTableOperation>(Assert.Single(Diff(context, before, after)));
        Assert.Equal("PK_Balance", operation.PrimaryKey.Name);
        Assert.Equal("PK_Invoice", PrimaryKey(after, "Bills"));
    }

    /// <summary>Explicit names and true key changes must still produce the appropriate operations.</summary>
    [Fact]
    public void RespectsExplicitKeyNamesAndColumnChanges()
    {
        using MigrationContext context = CreateContext();
        IModel before = Model(context, builder => AddEntity(builder, "Invoice", "Bills").HasKey("Id").HasName("Fixed"));
        IModel after = Model(context, builder => AddEntity(builder, "Invoice", "Bills").HasKey("Number").HasName("Fixed"));
        Assert.Equal("Fixed", PrimaryKey(before, "Bills"));
        Assert.Equal("Fixed", PrimaryKey(after, "Bills"));
        IReadOnlyList<MigrationOperation> changes = Diff(context, before, after);
        Assert.Contains(changes, operation => operation is DropPrimaryKeyOperation { Name: "Fixed" });
        Assert.Contains(changes, operation => operation is AddPrimaryKeyOperation { Name: "Fixed", Columns: ["Number"] });
    }

    /// <summary>Existing applications continue to get EF's conventional table-based constraint names.</summary>
    [Fact]
    public void LeavesDefaultNamingAloneWithoutOptIn()
    {
        using MigrationContext context = CreateContext();
        IModel ordinary = Model(context, builder => AddEntity(builder, "Invoice", "Bills"), stable: false);
        Assert.Equal("PK_Bills", PrimaryKey(ordinary, "Bills"));
    }

    /// <summary>A table shared by two entity mappings keeps its normal relational primary key.</summary>
    [Fact]
    public void LeavesSharedRowNamesAlone()
    {
        using MigrationContext context = CreateContext();
        IModel shared = Model(context, builder =>
            AddEntity(builder, "Invoice", "Bills").OwnsOne("Detail", "Detail", detail => detail.Property<int>("Quantity")));
        Assert.Equal("PK_Bills", PrimaryKey(shared, "Bills"));
    }

    /// <summary>Fully qualified entity identities receive distinct bounded names independent of their tables.</summary>
    [Fact]
    public void KeepsLongNamesDistinctWithinTheOpenEdgeLimit()
    {
        using MigrationContext context = CreateContext();
        IModel model = Model(context, builder =>
        {
            AddEntity(builder, "Billing.IncomingInvoiceWithAnEspeciallyLongName", "Received");
            AddEntity(builder, "Sales.IncomingInvoiceWithAnEspeciallyLongName", "Sold");
        });

        string first = PrimaryKey(model, "Received");
        string second = PrimaryKey(model, "Sold");
        Assert.NotEqual(first, second);
        Assert.InRange(first.Length, 1, 32);
        Assert.InRange(second.Length, 1, 32);
    }

    private static EntityTypeBuilder AddEntity(ModelBuilder builder, string entity, string table, bool withJson = false)
    {
        EntityTypeBuilder row = builder.Entity(entity).ToTable(table, "Shop");
        row.Property<int>("Id");
        row.Property<int>("Number");
        row.HasKey("Id");
        if (withJson)
        {
            row.OwnsOne("Details", "Details", owned =>
            {
                owned.Property<int>("Quantity");
                owned.ToJson();
            });
        }

        return row;
    }

    private static MigrationContext CreateContext()
        => new MigrationContext(new DbContextOptionsBuilder<MigrationContext>().UseOpenEdge("DSN=Offline").Options);

    private static IModel Model(MigrationContext context, Action<ModelBuilder> configure, bool stable = true)
    {
        ConventionSet conventions = ConventionSet.CreateConventionSet(context);
        if (stable)
        {
            IConventionSetPlugin plugin = new OpenEdgeStablePrimaryKeyNameConvention();
            plugin.ModifyConventions(conventions);
        }

        ModelBuilder builder = new ModelBuilder(conventions);
        configure(builder);
        return context.GetService<IModelRuntimeInitializer>().Initialize(builder.FinalizeModel(), designTime: true);
    }

    private static string PrimaryKey(IModel model, string table)
        => model.GetRelationalModel().FindTable(table, "Shop").PrimaryKey.Name;

    private static IReadOnlyList<MigrationOperation> Diff(MigrationContext context, IModel source, IModel target)
        => context.GetService<IMigrationsModelDiffer>().GetDifferences(source.GetRelationalModel(), target.GetRelationalModel());

    private static void AssertRename(MigrationContext context, IModel source, IModel target, string oldName, string newName)
    {
        IReadOnlyList<MigrationOperation> operations = Diff(context, source, target);
        Assert.IsType<RenameTableOperation>(Assert.Single(operations));
        MigrationCommand command = Assert.Single(context.GetService<IMigrationsSqlGenerator>().Generate(operations, target));
        Assert.Equal($"ALTER TABLE \"Shop\".\"{oldName}\" RENAME TO \"{newName}\"", command.CommandText.Trim());
    }
}
