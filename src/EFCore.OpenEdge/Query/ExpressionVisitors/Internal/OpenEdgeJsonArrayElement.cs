#nullable enable

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Moves the correlated JSON lookup outside a single-position scalar subquery.</summary>
internal static class OpenEdgeJsonArrayElement
{
    internal static SqlExpression? Translate(ScalarSubqueryExpression scalar, ISqlExpressionFactory sql)
    {
        if (scalar.Subquery is not
            {
                Tables: [FromSqlExpression positions], IsDistinct: false, GroupBy.Count: 0, Having: null,
                Limit: SqlConstantExpression { Value: 1 }, Predicate: { } predicate,
                Projection: [ProjectionExpression { Expression: JsonScalarExpression
                    {
                        Json: ColumnExpression document, Path: [{ ArrayIndex: ColumnExpression ordinal }]
                    } value } projection]
            } collection || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || ordinal.TableAlias != positions.Alias || ordinal.Name != name
            || !OpenEdgePrimitiveCollection.IsBoundedArray(document))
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

        return new JsonScalarExpression(document, [new PathSegment(index)], value.Type, value.TypeMapping, nullable: true);
    }
}
