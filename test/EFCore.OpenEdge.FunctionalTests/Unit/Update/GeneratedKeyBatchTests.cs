using System;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Checks the generated-value lookup before any batch can reach the driver.</summary>
public sealed class GeneratedKeyBatchTests
{
    /// <summary>SQL generation can describe a default insert even when its result cannot be located safely.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsUnknownOrMissingKeysWhilePreparingTheBatch(bool isKey)
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        using DbContext context = new DbContext(options);
        IModificationCommandFactory commands = context.GetService<IModificationCommandFactory>();
        NonTrackedModificationCommandParameters parameters = new NonTrackedModificationCommandParameters(
            "Items", "PUB", sensitiveLoggingEnabled: false);
        INonTrackedModificationCommand command = commands.CreateNonTrackedModificationCommand(parameters);
        command.EntityState = EntityState.Added;
        RelationalTypeMapping mapping = context.GetService<IRelationalTypeMappingSource>().GetMapping(typeof(int));
        command.AddColumnModification(new ColumnModificationParameters(
            "Id", originalValue: null, value: null, property: null, columnType: mapping.StoreType, typeMapping: mapping,
            read: true, write: false, key: isKey, condition: false, sensitiveLoggingEnabled: false, isNullable: false));

        StringBuilder sql = new StringBuilder();
        IUpdateSqlGenerator generator = context.GetService<IUpdateSqlGenerator>();
        ResultSetMapping result = generator.AppendInsertOperation(sql, command, 0, out bool requiresTransaction);
        Assert.Contains("DEFAULT VALUES", sql.ToString());
        Assert.Equal(ResultSetMapping.LastInResultSet, result);
        Assert.True(requiresTransaction);

        ModificationCommandBatch batch = context.GetService<IModificationCommandBatchFactory>().Create();
        NotSupportedException error = Assert.Throws<NotSupportedException>(() => batch.TryAddCommand(command));
        Assert.Contains("cannot retrieve a generated key", error.Message);
        Assert.Empty(batch.ModificationCommands);
    }
}
