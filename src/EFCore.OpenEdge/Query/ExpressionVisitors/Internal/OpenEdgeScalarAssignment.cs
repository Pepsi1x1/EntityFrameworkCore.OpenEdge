#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Moves scalar setter operations into an OpenEdge query assignment.</summary>
internal static class OpenEdgeScalarAssignment
{
    internal static UpdateExpression Rewrite(UpdateExpression update, ISqlExpressionFactory sql)
    {
        ColumnValueSetter[]? setters = null;
        for (int index = 0; index < update.ColumnValueSetters.Count; index++)
        {
            ColumnValueSetter setter = update.ColumnValueSetters[index];
            if (setter.Value is ScalarSubqueryExpression
                || Project(setter.Value, sql, out SelectExpression? query) is not { } value || query == null)
            {
                continue;
            }

            SelectExpression assignment = query.Update(query.Tables, query.Predicate, query.GroupBy, query.Having,
                [query.Projection[0].Update(value)], query.Orderings, query.Offset, query.Limit);
            setters ??= [.. update.ColumnValueSetters];
            setters[index] = new ColumnValueSetter(setter.Column, new ScalarSubqueryExpression(assignment));
        }

        return setters == null ? update : update.Update(update.SelectExpression, setters);
    }

    private static SqlExpression? Project(SqlExpression value, ISqlExpressionFactory sql, out SelectExpression? query)
    {
        // An empty scalar query yields NULL, so operations moved inside the
        // projection must also return NULL on a missing row. Changing a DISTINCT
        // projection or an ordinal sort key could change which row is selected.
        switch (value)
        {
            case ScalarSubqueryExpression { Subquery: { IsDistinct: false, Projection: [ProjectionExpression item] } source }
                when !source.Orderings.Any(order => order.Expression is SqlFragmentExpression):
                query = source;
                return item.Expression;

            case SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast:
                SqlExpression? operand = Project(cast.Operand, sql, out query);
                return operand == null ? null : sql.Convert(operand, cast.Type, cast.TypeMapping);

            case SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE",
                Arguments: [SqlExpression text, SqlConstantExpression { Value: "" } empty] } fallback:
                SqlExpression? projected = Project(text, sql, out query);
                if (projected == null || query is not
                    {
                        Projection: [{ Expression: ColumnExpression key }],
                        Orderings: [{ IsAscending: false } order],
                        Limit: SqlConstantExpression { Value: 1 }, Offset: null, GroupBy.Count: 0, Having: null
                    }
                    || !key.Equals(order.Expression) || key.Type != typeof(DateTime) && key.Type != typeof(DateOnly))
                {
                    return null;
                }

                // A fallback inside FETCH would never run when no child exists.
                // MAX of the projected descending date preserves the nulls-last
                // ordering and always yields one row, even for an empty input.
                SqlExpression latest = sql.Function("MAX", [key], true, [false], key.Type, key.TypeMapping);
                SqlExpression result = (SqlExpression)ReplacingExpressionVisitor.Replace(key, latest, projected);
                query = query.Update(query.Tables, query.Predicate, [], null, query.Projection, [], null, null);
                return fallback.Update(null, [result, empty]);

            case SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: [SqlExpression input],
                ArgumentsPropagateNullability: [true] } function:
                SqlExpression? argument = Project(input, sql, out query);
                return argument == null ? null : function.Update(null, [argument]);

            default:
                query = null;
                return null;
        }
    }
}
