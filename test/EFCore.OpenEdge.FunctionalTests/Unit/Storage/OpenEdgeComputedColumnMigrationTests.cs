using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks the lifetime of stored arithmetic triggers across actual EF model differences.</summary>
public sealed class OpenEdgeComputedColumnMigrationTests
{
    /// <summary>The migration retires exactly the triggers created for the source and preserves ordinary values.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetiresDedicatedTriggersBeforeRemovingTheComputation(bool dropColumn)
    {
        using DbContext context = CreateContext();
        IModel source = BuildModel(context, ConfigureComputedColumn);
        IModel target = BuildModel(context, entity =>
        {
            if (!dropColumn)
            {
                entity.Property<int>("Quantity");
                entity.Property<int>("Total");
            }
        });
        IMigrationsModelDiffer differ = context.GetService<IMigrationsModelDiffer>();
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        IRelationalModel original = source.GetRelationalModel();
        IReadOnlyList<MigrationOperation> create = differ.GetDifferences(null, original);
        IReadOnlyList<MigrationCommand> initial = generator.Generate(create, source);
        IReadOnlyList<MigrationOperation> changes = differ.GetDifferences(original, target.GetRelationalModel());
        IReadOnlyList<MigrationCommand> commands = generator.Generate(changes, target);

        Assert.Equal(3, initial.Count);
        Assert.Equal(dropColumn ? 4 : 3, commands.Count);
        AssertMatchingTrigger(initial[1], commands[0], "INSERT");
        AssertMatchingTrigger(initial[2], commands[1], "UPDATE");
        if (dropColumn)
        {
            Assert.Contains("DROP COLUMN \"Total\"", commands[2].CommandText);
            Assert.Contains("DROP COLUMN \"Quantity\"", commands[3].CommandText);
        }
        else
        {
            Assert.Equal("ALTER TABLE \"Shop\".\"Items\" ALTER COLUMN \"Total\" DROP DEFAULT", commands[2].CommandText);
        }
    }

    /// <summary>One computed column cannot retire the pair used by another column on the same table.</summary>
    [Fact]
    public void RejectsSharedTriggerRemoval()
    {
        using DbContext context = CreateContext();
        IModel source = BuildModel(context, entity =>
        {
            ConfigureComputedColumn(entity);
            entity.Property<int>("Other").HasComputedColumnSql("Quantity - 1");
        });
        IModel target = BuildModel(context, entity =>
        {
            entity.Property<int>("Quantity");
            entity.Property<int>("Total");
            entity.Property<int>("Other").HasComputedColumnSql("Quantity - 1");
        });
        IMigrationsModelDiffer differ = context.GetService<IMigrationsModelDiffer>();
        IReadOnlyList<MigrationOperation> changes = differ.GetDifferences(source.GetRelationalModel(), target.GetRelationalModel());
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();

        Assert.Throws<NotSupportedException>(() => generator.Generate(changes, target));
    }

    /// <summary>Moving the source operation to a different owner or omitting the target model fails safely.</summary>
    [Fact]
    public void RejectsMismatchedSourceAndTargetMetadata()
    {
        using DbContext context = CreateContext();
        IModel source = BuildModel(context, ConfigureComputedColumn);
        IModel target = BuildModel(context, entity => entity.Property<int>("Quantity"));
        IMigrationsModelDiffer differ = context.GetService<IMigrationsModelDiffer>();
        IReadOnlyList<MigrationOperation> changes = differ.GetDifferences(source.GetRelationalModel(), target.GetRelationalModel());
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        Assert.Throws<NotSupportedException>(() => generator.Generate(changes));
        MigrationOperation change = Assert.Single(changes);
        DropColumnOperation drop = Assert.IsType<DropColumnOperation>(change);
        drop.Schema = "Other";
        Assert.Throws<NotSupportedException>(() => generator.Generate(changes, target));
    }

    private static void AssertMatchingTrigger(MigrationCommand create, MigrationCommand drop, string action)
    {
        const string PREFIX = "DROP TRIGGER ";
        Assert.StartsWith(PREFIX + "\"Shop\".\"EF_C_", drop.CommandText);
        string trigger = drop.CommandText[PREFIX.Length..];
        Assert.StartsWith($"CREATE TRIGGER {trigger} BEFORE {action} ON \"Shop\".\"Items\"", create.CommandText);
    }

    private static void ConfigureComputedColumn(EntityTypeBuilder entity)
    {
        entity.Property<int>("Quantity");
        entity.Property<int>("Total").HasComputedColumnSql("\"Quantity\" + 1");
    }

    private static IModel BuildModel(DbContext context, Action<EntityTypeBuilder> configure)
    {
        ConventionSet conventions = ConventionSet.CreateConventionSet(context);
        ModelBuilder builder = new ModelBuilder(conventions);
        EntityTypeBuilder entity = builder.Entity("Item").ToTable("Items", "Shop");
        entity.Property<int>("Id");
        configure(entity);
        IModel model = builder.FinalizeModel();
        return context.GetService<IModelRuntimeInitializer>().Initialize(model, designTime: true);
    }

    private static DbContext CreateContext()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        return new DbContext(options);
    }
}
