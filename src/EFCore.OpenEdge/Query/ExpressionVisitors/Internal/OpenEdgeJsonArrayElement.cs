#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Moves the correlated JSON lookup outside a single-position scalar subquery.</summary>
internal static class OpenEdgeJsonArrayElement
{
    internal static SqlExpression? Translate(ScalarSubqueryExpression scalar, ISqlExpressionFactory sql)
    {
        if (UnwrapPage(scalar.Subquery, sql) is not
            {
                Tables: [FromSqlExpression positions], IsDistinct: false, GroupBy.Count: 0, Having: null,
                Limit: SqlConstantExpression { Value: 1 }, Predicate: { } predicate,
                Projection: [ProjectionExpression { Expression: JsonScalarExpression
                    { Json: ColumnExpression document } value } projection]
            } collection || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || !OpenEdgePrimitiveCollection.IsBoundedArray(document) && !OpenEdgeJsonScalar.IsBounded(document))
        {
            return null;
        }

        // Only one generated position can be lifted. Keep static array
        // indexes and property names on both sides of that position intact.
        ColumnExpression? ordinal = null;
        PathSegment[] path = [.. value.Path];
        int position = -1;
        for (int i = 0; i < path.Length; i++)
        {
            if (path[i].ArrayIndex is null or SqlConstantExpression or SqlParameterExpression)
            {
                continue;
            }

            if (ordinal != null || path[i].ArrayIndex is not ColumnExpression column
                || column.TableAlias != positions.Alias || column.Name != name)
            {
                return null;
            }

            ordinal = column;
            position = i;
        }

        if (ordinal == null)
        {
            return null;
        }

        // Only EF's single-row subqueries reach here. The original range check
        // can be omitted for natural array indexing because missing tokens are NULL.
        SqlExpression index;
        if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.LessThan, Left: ColumnExpression start }
            && ordinal.Equals(start) && collection.Orderings is [{ IsAscending: true } order]
            && ordinal.Equals(order.Expression)
            && collection.Offset is null or SqlConstantExpression { Value: int and >= 0 })
        {
            index = collection.Offset ?? sql.Constant(0, ordinal.TypeMapping);
        }
        else
        {
            // OpenEdge does not allow an outer document in the SELECT list of
            // a correlated scalar subquery. Keep filtering and sorting inside
            // while projecting the local ordinal alone.
            SelectExpression selection = collection.Update(collection.Tables, predicate, [], null,
                [projection.Update(ordinal)], collection.Orderings, collection.Offset, collection.Limit);
            index = new ScalarSubqueryExpression(selection);
        }

        path[position] = new PathSegment(index);
        return new JsonScalarExpression(document, path, value.Type, value.TypeMapping, nullable: true);
    }

    private static SelectExpression UnwrapPage(SelectExpression query, ISqlExpressionFactory sql)
    {
        if (query is not
            {
                Tables: [SelectExpression
                {
                    Alias: { } alias, Tables: [FromSqlExpression positions], IsDistinct: false,
                    GroupBy.Count: 0, Having: null, Limit: null,
                    Offset: SqlConstantExpression { Value: int skip } start
                } page],
                IsDistinct: false, Predicate: null, GroupBy.Count: 0, Having: null,
                Limit: SqlConstantExpression { Value: 1 },
                Projection: [{ Expression: ColumnExpression selected }], Orderings.Count: > 0
            } || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION) == null || selected.TableAlias != alias
            || query.Offset is not (null or SqlConstantExpression { Value: int and >= 0 })
            || query.Orderings.Count != page.Orderings.Count)
        {
            return query;
        }

        // ElementAt after Skip introduces a derived page. Collapse its offsets
        // only when both queries have precisely the same ordering.
        for (int i = 0; i < query.Orderings.Count; i++)
        {
            OrderingExpression inner = page.Orderings[i];
            OrderingExpression outer = query.Orderings[i];
            if (outer.Expression is not ColumnExpression key || key.TableAlias != alias
                || outer.IsAscending != inner.IsAscending
                || !page.Projection.Any(item => item.Alias == key.Name && item.Expression.Equals(inner.Expression)))
            {
                return query;
            }
        }

        if (page.Projection.FirstOrDefault(item => item.Alias == selected.Name) is not { } value)
        {
            return query;
        }

        // A bounded document has fewer than Int32.MaxValue positions. A sum
        // above that range is necessarily outside the array as well.
        long offset = Math.Max(0, skip);
        if (query.Offset is SqlConstantExpression { Value: int index })
        {
            offset += index;
        }

        bool sensitive = start.IsSensitive || query.Offset is SqlConstantExpression { IsSensitive: true };
        SqlExpression combined = sql.Constant((int)Math.Min(int.MaxValue, offset), sensitive, start.TypeMapping);
        return query.Update(page.Tables, page.Predicate, [], null, [value], page.Orderings, combined, query.Limit);
    }
}
