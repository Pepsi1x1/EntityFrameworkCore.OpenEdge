using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Identifies provider-generated column triggers in the design-time relational model.</summary>
internal sealed class OpenEdgeRelationalAnnotationProvider(
    RelationalAnnotationProviderDependencies dependencies, ISqlGenerationHelper sql)
    : RelationalAnnotationProvider(dependencies)
{
    internal const string COMPUTED_TRIGGER_COLUMN = "OpenEdge:ComputedTriggerColumn";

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
