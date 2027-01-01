using System;
using System.Collections.Generic;
using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks migration differences between actual source and indexed target models.</summary>
public sealed class OpenEdgeIndexMigrationTests
{
    /// <summary>Adding an index does not shrink an existing VARCHAR to the key convention's default width.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeepsExistingWidthWhenAddingIndex(bool unique)
    {
        using MigrationContext context = CreateContext();
        IModel source = BuildModel(context, entity => entity.HasNoKey());
        IModel target = BuildModel(context, entity =>
        {
            entity.HasNoKey();
            entity.HasIndex("Label").IsUnique(unique);
        });

        MigrationCommand command = Assert.Single(Commands(context, source, target));
        Assert.StartsWith(unique ? "CREATE UNIQUE INDEX" : "CREATE INDEX", command.CommandText);
        Assert.Contains("ON \"Items\" (\"Label\")", command.CommandText);
    }

    /// <summary>Requiredness still changes before a key is added.</summary>
    [Fact]
    public void RetainsNullabilityChangeForNewPrimaryKey()
    {
        using MigrationContext context = CreateContext();
        IModel source = BuildModel(context, entity => entity.HasNoKey());
        IModel target = BuildModel(context, entity => entity.HasKey("Label"));

        IReadOnlyList<MigrationCommand> commands = Commands(context, source, target);
        Assert.Contains(commands, command => command.CommandText.Contains("SET NOT NULL", StringComparison.Ordinal));
        Assert.Contains(commands, command => command.CommandText.Contains("PRIMARY KEY", StringComparison.Ordinal));
        Assert.DoesNotContain(commands, command => command.CommandText.Contains("PRO_SQL_WIDTH", StringComparison.Ordinal));
    }

    /// <summary>An explicit reduction still needs a data migration, even when it matches the key convention.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsExplicitNarrowingWhenAddingIndex(bool specifyType)
    {
        using MigrationContext context = CreateContext();
        IModel source = BuildModel(context, entity => entity.HasNoKey());
        IModel target = BuildModel(context, entity =>
        {
            entity.HasNoKey();
            if (specifyType)
            {
                entity.Property<string>("Label").HasColumnType("VARCHAR(255)");
            }
            else
            {
                entity.Property<string>("Label").HasMaxLength(255);
            }

            entity.HasIndex("Label");
        });

        Assert.Throws<NotSupportedException>(() => Commands(context, source, target));
    }

    private static IModel BuildModel(MigrationContext context, Action<EntityTypeBuilder> configure)
    {
        ModelBuilder builder = new ModelBuilder(ConventionSet.CreateConventionSet(context));
        EntityTypeBuilder entity = builder.Entity("Item").ToTable("Items");
        entity.Property<string>("Label");
        configure(entity);
        return context.GetService<IModelRuntimeInitializer>().Initialize(builder.FinalizeModel(), designTime: true);
    }

    private static IReadOnlyList<MigrationCommand> Commands(MigrationContext context, IModel source, IModel target)
    {
        IReadOnlyList<MigrationOperation> operations = context.GetService<IMigrationsModelDiffer>()
            .GetDifferences(source.GetRelationalModel(), target.GetRelationalModel());
        return context.GetService<IMigrationsSqlGenerator>().Generate(operations, target);
    }

    private static MigrationContext CreateContext()
        => new MigrationContext(new DbContextOptionsBuilder<MigrationContext>().UseOpenEdge("DSN=Offline").Options);
}
