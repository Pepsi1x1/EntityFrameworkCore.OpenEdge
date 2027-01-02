using System;
using System.Collections.Generic;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Carries dump names and provider-generated column triggers into design-time migration operations.</summary>
internal sealed class OpenEdgeRelationalAnnotationProvider(
    RelationalAnnotationProviderDependencies dependencies, ISqlGenerationHelper sql)
    : RelationalAnnotationProvider(dependencies)
{
    internal const string COMPUTED_TRIGGER_COLUMN = "OpenEdge:ComputedTriggerColumn";

    /// <inheritdoc />
    public override IEnumerable<IAnnotation> For(ITable table, bool designTime)
    {
        if (!designTime)
        {
            yield break;
        }

        string name = null;
        foreach (ITableMapping mapping in table.EntityTypeMappings)
        {
            if (mapping.TypeBase[OpenEdgeStableDumpNameConvention.DUMP_NAME] is object value)
            {
                string configured = OpenEdgeStableDumpNameConvention.Validate(value);
                if (name != null && name != configured)
                {
                    throw new InvalidOperationException($"Conflicting OpenEdge dump names for table '{table.Name}'.");
                }

                name = configured;
            }
        }

        if (name != null)
        {
            yield return new Annotation(OpenEdgeStableDumpNameConvention.DUMP_NAME, name);
        }
    }

    /// <inheritdoc />
    public override IEnumerable<IAnnotation> For(IColumn column, bool designTime)
    {
        if (designTime && OpenEdgeIntegerComputation.HasDedicatedTriggers(column))
        {
            string table = sql.DelimitIdentifier(column.Table.Name, column.Table.Schema);
            string name = sql.DelimitIdentifier(column.Name);
            yield return new Annotation(COMPUTED_TRIGGER_COLUMN, $"{table}.{name}");
        }
    }
}
