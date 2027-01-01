#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Enforces EF's identity resolution rules for owned elements projected from a JSON rowset.</summary>
internal sealed class OpenEdgeJsonIdentity : ExpressionVisitor
{
    private OpenEdgeJsonIdentity()
    {
    }

    internal static void Validate(Expression shaper)
        => new OpenEdgeJsonIdentity().Visit(shaper);

    protected override Expression VisitExtension(Expression node)
    {
        // A pushed-down SelectMany returns each element in its own JSON column.
        // Its ordinal is no longer part of the JsonQueryExpression key path.
        // Resolving these rows by owner alone would reuse the first sibling.
        if (node is StructuralTypeShaperExpression
            {
                StructuralType: IEntityType,
                ValueBufferExpression: ProjectionBindingExpression { QueryExpression: SelectExpression source } binding
            }
            && source.GetProjection(binding) is JsonQueryExpression { IsCollection: false } element
            && ReadsArrayElement(source, element.JsonColumn))
        {
            throw new InvalidOperationException(RelationalStrings.JsonProjectingQueryableOperationNoTrackingWithIdentityResolution(
                nameof(QueryTrackingBehavior.NoTrackingWithIdentityResolution)));
        }

        return base.VisitExtension(node);
    }

    private static bool ReadsArrayElement(SelectExpression source, ColumnExpression column)
    {
        foreach (TableExpressionBase table in source.Tables)
        {
            TableExpressionBase target = table is JoinExpressionBase join ? join.Table : table;
            if (target is not SelectExpression rows || rows.Alias != column.TableAlias)
            {
                continue;
            }

            SqlExpression? projected = rows.Projection.FirstOrDefault(item => item.Alias == column.Name)?.Expression;
            return projected switch
            {
                ColumnExpression forwarded => ReadsArrayElement(rows, forwarded),
                JsonScalarExpression scalar when rows.Tables is [FromSqlExpression positions]
                    && positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is string ordinal
                    => scalar.Path.Any(segment => segment.ArrayIndex is ColumnExpression index
                        && index.TableAlias == positions.Alias && index.Name == ordinal),
                _ => false
            };
        }

        return false;
    }
}
