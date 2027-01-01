#nullable enable

using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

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
        SqlExpression request = sql.Constant("^" + pointer[1..], text);
        SqlExpression mask = OpenEdgeJsonScalar.Lookup(document, request, sql, text);
        SqlExpression position = sql.Add(ordinal, sql.Constant(2, ordinal.TypeMapping));
        SqlExpression first = sql.Function("SUBSTRING", [mask, position, sql.Constant(1)],
            nullable: true, argumentsPropagateNullability: [true, true, false], typeof(string), text);
        select.ApplyPredicate(sql.Equal(first, sql.Constant("1", text)));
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
}
