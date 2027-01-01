using System;
using System.Collections.Generic;
using System.Data.Odbc;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Checks the generated token and the original predicate on the actual ODBC command.</summary>
public sealed class OpenEdgeVersionTests
{
    /// <summary>Binding a tracked write twice generates independent tokens without changing the original value.</summary>
    [Theory]
    [InlineData(EntityState.Added)]
    [InlineData(EntityState.Modified)]
    public void EachExecutionUsesANewVersionAndRetainsReadback(EntityState state)
    {
        using DbContext context = CreateContext();
        byte[] original = Guid.NewGuid().ToByteArray();
        IModificationCommand modification = CreateCommand(context, state, original);
        ModificationCommandBatch batch = context.GetService<IModificationCommandBatchFactory>().Create();
        IRelationalCommandBuilder builder = GetBatchBuilder(context);
        Assert.True(batch.TryAddCommand(modification));
        batch.Complete(moreBatchesExpected: false);
        Assert.True(batch.RequiresTransaction);
        IColumnModification version = modification.ColumnModifications.Single(column => column.ColumnName == "Version");
        Assert.True(version.IsRead);
        Assert.True(version.IsWrite);
        Assert.Equal(state == EntityState.Modified, version.IsCondition);

        IRelationalParameter write = builder.Parameters.Single(parameter => parameter.InvariantName == version.ParameterName);
        byte[] first = BindVersion(write);
        byte[] retry = BindVersion(write);
        Assert.Equal(16, first.Length);
        Assert.NotEqual(original, first);
        Assert.NotEqual(first, retry);
        if (state == EntityState.Modified)
        {
            Assert.Equal(original, version.OriginalValue);
            Assert.NotEqual(version.ParameterName, version.OriginalParameterName);
            Assert.Contains(builder.Parameters, parameter => parameter.InvariantName == version.OriginalParameterName);
        }
    }

    /// <summary>Deleting a row checks only its original version.</summary>
    [Fact]
    public void DeleteOnlyComparesTheOriginalVersion()
    {
        using DbContext context = CreateContext();
        byte[] original = Guid.NewGuid().ToByteArray();
        IModificationCommand modification = CreateCommand(context, EntityState.Deleted, original);
        ModificationCommandBatch batch = context.GetService<IModificationCommandBatchFactory>().Create();
        IRelationalCommandBuilder builder = GetBatchBuilder(context);
        Assert.True(batch.TryAddCommand(modification));
        batch.Complete(moreBatchesExpected: false);
        IColumnModification version = modification.ColumnModifications.Single(column => column.ColumnName == "Version");
        Assert.False(version.IsRead);
        Assert.False(version.IsWrite);
        Assert.Equal(original, version.OriginalValue);
        Assert.Contains(builder.Parameters, parameter => parameter.InvariantName == version.OriginalParameterName);
    }

    /// <summary>A conflicting length must fail during batch construction before a value can be truncated.</summary>
    [Fact]
    public void RejectsAConflictingColumnWidth()
    {
        using DbContext context = CreateContext(versionSize: 8);
        IModificationCommand modification = CreateCommand(context, EntityState.Added, []);
        ModificationCommandBatch batch = context.GetService<IModificationCommandBatchFactory>().Create();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => batch.TryAddCommand(modification));
        Assert.Contains("VARBINARY(16)", error.Message);
        Assert.Empty(batch.ModificationCommands);
    }

    private static DbContext CreateContext(int versionSize = 16)
    {
        DbContextOptionsBuilder options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline")
            .EnableServiceProviderCaching(false)
            .ReplaceService<IRelationalCommandBuilderFactory, TrackingCommandBuilderFactory>();
        using DbContext conventions = new DbContext(options.Options);
        ModelBuilder model = new ModelBuilder(ConventionSet.CreateConventionSet(conventions));
        model.SharedTypeEntity<Dictionary<string, object>>("Items", entity =>
        {
            entity.IndexerProperty<int>("Id").ValueGeneratedNever();
            entity.HasKey("Id");
            entity.IndexerProperty<string>("Name");
            entity.IndexerProperty<byte[]>("Version").UseOpenEdgeSaveChangesVersion().HasMaxLength(versionSize);
        });
        return new DbContext(options.UseModel(model.FinalizeModel()).Options);
    }

    private static IModificationCommand CreateCommand(DbContext context, EntityState state, byte[] original)
    {
        Dictionary<string, object> item = new Dictionary<string, object>
        {
            ["Id"] = 1,
            ["Name"] = "Item",
            ["Version"] = state == EntityState.Added ? Array.Empty<byte>() : original
        };
        context.Set<Dictionary<string, object>>("Items").Attach(item).State = state;
        IUpdateAdapter adapter = context.GetService<IUpdateAdapterFactory>().Create();
        IUpdateEntry entry = Assert.Single(adapter.GetEntriesToSave());
        ITable table = entry.EntityType.GetTableMappings().Single().Table;
        int index = 0;
        ModificationCommandParameters parameters = new ModificationCommandParameters(
            table, sensitiveLoggingEnabled: false, generateParameterName: () => $"p{index++}");
        IModificationCommand command = context.GetService<IModificationCommandFactory>().CreateModificationCommand(parameters);
        command.AddEntry(entry, mainEntry: true);
        return command;
    }

    private static IRelationalCommandBuilder GetBatchBuilder(DbContext context)
        => Assert.IsType<TrackingCommandBuilderFactory>(context.GetService<IRelationalCommandBuilderFactory>()).LastCreated;

    private static byte[] BindVersion(IRelationalParameter parameter)
    {
        using OdbcCommand command = new OdbcCommand();
        parameter.AddDbParameter(command, new Dictionary<string, object>());
        Assert.Single(command.Parameters);
        return Assert.IsType<byte[]>(command.Parameters[0].Value);
    }
}
