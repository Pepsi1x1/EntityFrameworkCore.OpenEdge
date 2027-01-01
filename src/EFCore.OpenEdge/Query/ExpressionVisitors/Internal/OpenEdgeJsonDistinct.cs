#nullable enable

using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Retains the first ordinal of each structurally distinct object in a bounded JSON array.</summary>
internal static class OpenEdgeJsonDistinct
{
    internal static bool TryApply(ShapedQueryExpression source, ISqlExpressionFactory sql)
    {
        // Only the original, unfiltered element projection has the same equality
        // and ordering as the array. A page or filter can remove the first copy.
        if (source.QueryExpression is not SelectExpression
            {
                Tables: [FromSqlExpression positions], IsDistinct: false, GroupBy.Count: 0, Having: null,
                Limit: null, Offset: null, Orderings: [{ IsAscending: true, Expression: ColumnExpression ordinal }],
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.LessThan, Left: ColumnExpression lower,
                    Right: SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: SqlFunctionExpression
                    {
                        Name: OpenEdgeJsonFunctions.FUNCTION_NAME,
                        Arguments: [ColumnExpression document, SqlConstantExpression { Value: string pointer, TypeMapping: { } text }]
                    } }
                }
            } select || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || ordinal.TableAlias != positions.Alias || ordinal.Name != name || !ordinal.Equals(lower)
            || !pointer.StartsWith('#') || !OpenEdgeJsonScalar.IsBounded(document))
        {
            return false;
        }

        if (source.ShaperExpression is not RelationalStructuralTypeShaperExpression
                { ValueBufferExpression: ProjectionBindingExpression binding }
            || select.GetProjection(binding) is not JsonQueryExpression
                { IsCollection: false, Path: [.., { ArrayIndex: ColumnExpression index }] } element
            || !element.JsonColumn.Equals(document) || !index.Equals(ordinal))
        {
            return false;
        }

        // A relational DISTINCT would either expose the unmapped ordinal as
        // an entity key or include it in the projection and keep duplicates.
        // Keep it for owned shapers while comparing only the underlying values.
        select.ApplyPredicate(FirstOccurrences(document, pointer, ordinal, sql, text).Predicate);
        if (element.StructuralType is IComplexType)
        {
            // Distinct complex values no longer have a collection identifier.
            // Let EF clear it so collection shaping enforces its normal rules.
            // The mask already supplies the SQL deduplication for aggregates.
            select.ApplyDistinct();
            select.IsDistinct = false;
        }

        return true;
    }

    internal static SqlExpression? Count(SqlExpression filter, ColumnExpression document, string array,
        ColumnExpression ordinal, ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        if (!array.StartsWith('#') || !OpenEdgeJsonScalar.IsBounded(document))
        {
            return null;
        }

        (SqlExpression mask, SqlExpression first) = FirstOccurrences(document, array, ordinal, sql, text);
        if (!first.Equals(filter))
        {
            return null;
        }

        // A correlated COUNT across the ordinal source can exceed OpenEdge's
        // temporary index width. Count set bits in the mask instead. Remove the
        // presence marker first, including when the entire token is just 0 or 1.
        SqlExpression bits = sql.Function("SUBSTRING", [mask, sql.Constant(2)], true, [true, false], typeof(string), text);
        SqlExpression ones = sql.Function("REPLACE", [bits, sql.Constant("0", text), sql.Constant(string.Empty, text)],
            true, [true, false, false], typeof(string), text);
        return sql.Function("LENGTH", [ones], true, [true], typeof(int), ordinal.TypeMapping);
    }

    private static (SqlExpression Mask, SqlExpression Predicate) FirstOccurrences(
        ColumnExpression document, string pointer, ColumnExpression ordinal, ISqlExpressionFactory sql, RelationalTypeMapping text)
    {
        SqlExpression request = sql.Constant("^" + pointer[1..], text);
        SqlExpression mask = OpenEdgeJsonScalar.Lookup(document, request, sql, text);
        SqlExpression position = sql.Add(ordinal, sql.Constant(2, ordinal.TypeMapping));
        SqlExpression first = sql.Function("SUBSTRING", [mask, position, sql.Constant(1)],
            nullable: true, argumentsPropagateNullability: [true, true, false], typeof(string), text);
        return (mask, sql.Equal(first, sql.Constant("1", text)));
    }
}
