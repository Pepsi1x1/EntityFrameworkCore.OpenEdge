using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Retains the source column identity on DROP COLUMN, which otherwise lacks the old definition.</summary>
internal sealed class OpenEdgeMigrationsAnnotationProvider : IMigrationsAnnotationProvider
{
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IColumn column)
    {
        IAnnotation marker = column.FindAnnotation(OpenEdgeRelationalAnnotationProvider.COMPUTED_TRIGGER_COLUMN);
        if (marker != null)
        {
            yield return marker;
        }
    }

    // Other removals carry no provider metadata.
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IRelationalModel model) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(ITable table) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IView view) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IViewColumn column) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IUniqueConstraint constraint) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(ITableIndex index) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(IForeignKeyConstraint foreignKey) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(ISequence sequence) => [];
    IEnumerable<IAnnotation> IMigrationsAnnotationProvider.ForRemove(ICheckConstraint checkConstraint) => [];
}
