#nullable enable

using System;
using System.Collections.Generic;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update.Internal;

/// <summary>Generates a fresh binary token when each ODBC command is created, including retries.</summary>
internal sealed class OpenEdgeVersionParameter(string name, string parameterName, RelationalTypeMapping mapping)
    : IRelationalParameter
{
    /// <inheritdoc />
    public string InvariantName => name;

    /// <inheritdoc />
    public void AddDbParameter(DbCommand command, object? value)
        => command.Parameters.Add(mapping.CreateParameter(command, parameterName, Guid.NewGuid().ToByteArray(), nullable: false));

    /// <inheritdoc />
    public void AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues)
        => this.AddDbParameter(command, (object?)null);

    internal static void PrepareWrites(IReadOnlyModificationCommand command)
    {
        if (command.Entries.Count == 0 || command.EntityState is not (EntityState.Added or EntityState.Modified))
        {
            return;
        }

        foreach (IColumnModification column in command.ColumnModifications)
        {
            if (!column.Property.IsOpenEdgeSaveChangesVersion())
            {
                continue;
            }

            if (command.StoreStoredProcedure != null || column.IsKey || !column.IsRead || !column.UseParameter
                || column.Property is not { IsConcurrencyToken: true, ValueGenerated: ValueGenerated.OnAddOrUpdate }
                || column.TypeMapping is not { Converter: null, Size: OpenEdgeVersionPropertyBuilderExtensions.VERSION_SIZE } mapping
                || !mapping.StoreTypeNameBase.Equals("varbinary", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"OpenEdge SaveChanges version '{column.ColumnName}' requires a generated non-key VARBINARY(16) concurrency token on a table.");
            }

            // Preserve IsRead and the original-value predicate. The generated
            // parameter belongs in SET/VALUES and never replaces the WHERE value.
            column.IsWrite = true;
        }
    }
}
