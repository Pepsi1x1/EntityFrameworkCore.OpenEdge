#nullable enable

using System;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Keeps the first ordinal of each distinct primitive in an unfiltered JSON array.</summary>
internal static class OpenEdgePrimitiveDistinct
{
    internal static bool TryApply(ShapedQueryExpression source, ISqlExpressionFactory sql)
    {
        if (source.QueryExpression is not SelectExpression
            {
                Tables: [FromSqlExpression positions], IsDistinct: false, GroupBy.Count: 0, Having: null,
                Limit: null, Offset: null, Orderings: [{ IsAscending: true, Expression: ColumnExpression ordinal }],
                Predicate: SqlBinaryExpression { OperatorType: ExpressionType.LessThan, Left: ColumnExpression lower }
            } select || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || ordinal.TableAlias != positions.Alias || ordinal.Name != name || !ordinal.Equals(lower))
        {
            return false;
        }

        // EF converts a nullable value binding back to its declared element type.
        // Do not remove a user projection, a filter, or an explicit sort.
        Expression shaper = source.ShaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } conversion
            ? conversion.Operand
            : source.ShaperExpression;
        if (shaper is not ProjectionBindingExpression binding
            || select.GetProjection(binding) is not JsonScalarExpression
            {
                Json: ColumnExpression document, Path: [{ ArrayIndex: ColumnExpression position }]
            } scalar || !ordinal.Equals(position)
            || (Nullable.GetUnderlyingType(source.ShaperExpression.Type) ?? source.ShaperExpression.Type) != scalar.Type
            || OpenEdgePrimitiveCollection.FirstOccurrence(document, ordinal, sql) is not { } predicate)
        {
            return false;
        }

        // A SQL DISTINCT over both the value and its ordinal would keep every
        // duplicate. Filtering by first occurrence preserves EF's row identity.
        select.ApplyPredicate(predicate);
        return true;
    }
}
