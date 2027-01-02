using System;
using System.Collections.Generic;
using System.Linq;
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

/// <summary>Checks OpenEdge dump file names in migration operations without connecting to a database.</summary>
public sealed class OpenEdgeStableDumpNameTests
{
    private const string DUMP_NAME = "OpenEdge:DumpName";

    /// <summary>Renaming a table must leave the old SQL name available for a new entity.</summary>
    [Fact]
    public void ReusesPhysicalNameAfterRenameWithoutAlteringTheOriginalDumpName()
    {
        using MigrationContext context = CreateContext();
        IModel original = Model(context, builder => Add(builder, "Customer", "Customers"));
        IModel renamed = Model(context, builder => Add(builder, "Customer", "Clients"));
        IModel reused = Model(context, builder =>
        {
            Add(builder, "Customer", "Clients");
            Add(builder, "OtherCustomer", "Customers");
        });

        CreateTableOperation first = Assert.Single(Diff(context, null, original).OfType<CreateTableOperation>());
        string firstName = Assert.IsType<string>(first[DUMP_NAME]);
        Assert.Matches("^EF[0-9A-F]{30}$", firstName);
        Assert.Equal(firstName, renamed.FindEntityType("Customer")[DUMP_NAME]);
        Assert.Equal(firstName, reused.FindEntityType("Customer")[DUMP_NAME]);
        Assert.Contains($"PRO_DUMP_NAME '{firstName}'", CreateSql(context, first));

        IReadOnlyList<MigrationOperation> rename = Diff(context, original, renamed);
        Assert.IsType<RenameTableOperation>(Assert.Single(rename));
        Assert.Equal("ALTER TABLE \"Shop\".\"Customers\" RENAME TO \"Clients\"",
            Assert.Single(context.GetService<IMigrationsSqlGenerator>().Generate(rename, renamed)).CommandText.Trim());
        CreateTableOperation replacement = Assert.IsType<CreateTableOperation>(Assert.Single(Diff(context, renamed, reused)));
        Assert.Equal("Customers", replacement.Name);
        string nextName = Assert.IsType<string>(replacement[DUMP_NAME]);
        Assert.NotEqual(firstName, nextName);
        Assert.Contains($"PRO_DUMP_NAME '{nextName}'", CreateSql(context, replacement));
    }

    /// <summary>The full entity identity and schema keep otherwise identical dump names distinct.</summary>
    [Fact]
    public void NamesAreStableAcrossModelsAndDistinctAcrossOwners()
    {
        using MigrationContext context = CreateContext();
        string original = Name("Local.Receipt", "North");
        Assert.Equal(original, Name("Local.Receipt", "North"));
        Assert.NotEqual(original, Name("Local.Receipt", "South"));
        Assert.NotEqual(original, Name("Remote.Receipt", "North"));

        string Name(string entity, string owner)
        {
            IModel model = Model(context, builder => Add(builder, entity, "Bills", owner));
            return Assert.IsType<string>(model.FindEntityType(entity)[DUMP_NAME]);
        }
    }

    /// <summary>A snapshot annotation works without the convention and survives operation-only script generation.</summary>
    [Fact]
    public void PreservesConfiguredNamesInSnapshotsAndStandaloneOperations()
    {
        using MigrationContext context = CreateContext();
        IModel snapshot = Model(context, builder =>
            Add(builder, "Receipt", "Bills").HasAnnotation(DUMP_NAME, "Receipts_Export"), stable: false);
        IModel target = Model(context, builder =>
            Add(builder, "Receipt", "Bills").HasAnnotation(DUMP_NAME, "Receipts_Export"));
        Assert.Empty(Diff(context, snapshot, target));
        CreateTableOperation create = Assert.Single(Diff(context, null, snapshot).OfType<CreateTableOperation>());
        Assert.Equal("Receipts_Export", create[DUMP_NAME]);
        Assert.EndsWith("PRO_DUMP_NAME 'Receipts_Export'", CreateSql(context, create).Trim());
    }

    /// <summary>Opting in later cannot overwrite an administrator's existing dump setting.</summary>
    [Fact]
    public void LeavesUnconfiguredAndExistingTablesUntouched()
    {
        using MigrationContext context = CreateContext();
        IModel original = Model(context, builder => Add(builder, "Customer", "Customers"), stable: false);
        IModel optedIn = Model(context, builder => Add(builder, "Customer", "Customers"));
        CreateTableOperation create = Assert.Single(Diff(context, null, original).OfType<CreateTableOperation>());
        Assert.Null(create[DUMP_NAME]);
        Assert.DoesNotContain("PRO_DUMP_NAME", CreateSql(context, create));
        IMigrationsSqlGenerator sql = context.GetService<IMigrationsSqlGenerator>();
        Assert.Empty(sql.Generate(Diff(context, original, optedIn), optedIn));
        Assert.Empty(sql.Generate(Diff(context, optedIn, original), original));
    }

    /// <summary>Dump file names must be unique across owners in the same model.</summary>
    [Fact]
    public void RejectsConflictingExplicitNames()
    {
        using MigrationContext context = CreateContext();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Model(context, builder =>
        {
            Add(builder, "Receipt", "Receipts", "Shop").HasAnnotation(DUMP_NAME, "Account");
            Add(builder, "Payment", "Payments", "Billing").HasAnnotation(DUMP_NAME, "ACCOUNT");
        }));
        Assert.Contains("already assigned", error.Message);
    }

    /// <summary>A hand-edited migration must not put an invalid file name into SQL.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("../dump")]
    [InlineData("File' --")]
    [InlineData("A12345678901234567890123456789012")]
    public void RejectsInvalidOperationNames(string value)
    {
        using MigrationContext context = CreateContext();
        CreateTableOperation create = new CreateTableOperation { Name = "Orders", [DUMP_NAME] = value };
        Assert.Throws<InvalidOperationException>(() => CreateSql(context, create));
    }

    private static EntityTypeBuilder Add(ModelBuilder builder, string entity, string table, string owner = "Shop")
    {
        EntityTypeBuilder row = builder.Entity(entity).ToTable(table, owner);
        row.Property<int>("Id");
        row.HasKey("Id");
        return row;
    }

    private static MigrationContext CreateContext()
        => new MigrationContext(new DbContextOptionsBuilder<MigrationContext>().UseOpenEdge("DSN=Offline").Options);

    private static IModel Model(MigrationContext context, Action<ModelBuilder> configure, bool stable = true)
    {
        ConventionSet conventions = ConventionSet.CreateConventionSet(context);
        conventions.Add(new OpenEdgeStablePrimaryKeyNameConvention());
        if (stable)
        {
            IConventionSetPlugin plugin = new OpenEdgeStableDumpNameConvention();
            plugin.ModifyConventions(conventions);
        }

        ModelBuilder builder = new ModelBuilder(conventions);
        configure(builder);
        return context.GetService<IModelRuntimeInitializer>().Initialize(builder.FinalizeModel(), designTime: true);
    }

    private static IReadOnlyList<MigrationOperation> Diff(MigrationContext context, IModel source, IModel target)
        => context.GetService<IMigrationsModelDiffer>().GetDifferences(source?.GetRelationalModel(), target.GetRelationalModel());

    private static string CreateSql(MigrationContext context, CreateTableOperation operation)
        => Assert.Single(context.GetService<IMigrationsSqlGenerator>().Generate([operation])).CommandText;
}
