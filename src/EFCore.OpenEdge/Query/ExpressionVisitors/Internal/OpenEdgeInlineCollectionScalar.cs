#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Evaluates inline integer collections whose rows refer to the containing query.</summary>
internal static class OpenEdgeInlineCollectionScalar
{
    internal static SqlExpression? Translate(ScalarSubqueryExpression scalar, ISqlExpressionFactory sql,
        ExpressionVisitor visitor)
    {
        if (scalar.Type != typeof(int) || scalar.TypeMapping?.Converter != null
            || scalar.Subquery is not
            {
                Tables: [ValuesExpression { RowValues: { Count: > 0 } rows } values],
                Predicate: null, GroupBy.Count: 0, Having: null, IsDistinct: false,
                Projection: [{ Expression: { } result }]
            } select || !rows.Any(row => Unwrap(row.Values[^1]) is ColumnExpression column && column.TableAlias != values.Alias))
        {
            return null;
        }

        // A derived VALUES source cannot see its parent in OpenEdge. Keep the
        // expression in the parent's scope and preserve EF's row order.
        if (result is ColumnExpression item && select is
            {
                Limit: SqlConstantExpression { Value: 1 }, Offset: ColumnExpression index,
                Orderings: [{ IsAscending: true, Expression: ColumnExpression ordinal }]
            } && values.ColumnNames is [string position, string value]
            && item.TableAlias == values.Alias && item.Name == value
            && ordinal.TableAlias == values.Alias && ordinal.Name == position
            && index.TableAlias != values.Alias && index.Type == typeof(int) && index.TypeMapping?.Converter == null)
        {
            return Index(values, index, sql, visitor);
        }

        if (result is SqlFunctionExpression
            {
                IsBuiltIn: true, Name: "MIN" or "MAX", Arguments: [ColumnExpression key]
            } aggregate && select is { Offset: null, Limit: null, Orderings.Count: 0 }
            && key.TableAlias == values.Alias && key.Name == values.ColumnNames[^1] && key.Type == typeof(int))
        {
            return Extremum(values, aggregate, sql, visitor);
        }

        return null;
    }

    private static SqlExpression? Index(ValuesExpression source, ColumnExpression index,
        ISqlExpressionFactory sql, ExpressionVisitor visitor)
    {
        if (visitor.Visit(source) is not ValuesExpression { RowValues: { } rows })
        {
            return null;
        }

        List<CaseWhenClause> choices = new List<CaseWhenClause>(rows.Count);
        for (int position = 0; position < rows.Count; position++)
        {
            RowValueExpression row = rows[position];
            if (row.Values[0] is not SqlConstantExpression { Value: int number } ordinal || number != position
                || Read(row, source) is not { } value)
            {
                return null;
            }

            // No matching position yields NULL, like an empty scalar subquery.
            SqlExpression match = sql.Equal(index, ordinal);
            choices.Add(new CaseWhenClause(match, value));
        }

        return sql.Case(choices, null);
    }

    private static SqlExpression? Extremum(ValuesExpression source, SqlFunctionExpression aggregate,
        ISqlExpressionFactory sql, ExpressionVisitor visitor)
    {
        if (visitor.Visit(source) is not ValuesExpression { RowValues: { } rows })
        {
            return null;
        }

        bool minimum = aggregate.Name == "MIN";
        string function = minimum ? "LEAST" : "GREATEST";
        SqlExpression? result = null;
        SqlExpression? present = null;
        bool required = false;
        foreach (RowValueExpression row in rows)
        {
            if (Read(row, source) is not { } value)
            {
                return null;
            }

            if (value is SqlConstantExpression { Value: null })
            {
                continue;
            }

            if (value is ColumnExpression { IsNullable: true })
            {
                // SQL aggregates ignore NULLs. Use a neutral value only
                // while comparing, restoring NULL for an all-null input.
                SqlExpression exists = sql.IsNotNull(value);
                present = present == null ? exists : sql.OrElse(present, exists);
                SqlExpression neutral = sql.Constant(minimum ? int.MaxValue : int.MinValue, aggregate.TypeMapping);
                value = sql.Coalesce(value, neutral);
            }
            else
            {
                required = true;
            }

            result = result == null ? value
                : sql.Function(function, [result, value], false, [false, false], typeof(int), aggregate.TypeMapping);
        }

        return required || present == null || result == null
            ? result
            : sql.Case([new CaseWhenClause(present, result)], null);
    }

    private static SqlExpression? Read(RowValueExpression row, ValuesExpression source)
    {
        SqlExpression value = Unwrap(row.Values[^1]);
        return value.TypeMapping?.Converter == null && value.Type == typeof(int)
            && (value is SqlConstantExpression { Value: int or null }
                || value is ColumnExpression column && column.TableAlias != source.Alias)
                    ? value
                    : null;
    }

    private static SqlExpression Unwrap(SqlExpression value)
        => value is SqlUnaryExpression { OperatorType: ExpressionType.Convert } conversion
            && conversion.Type == typeof(int) && conversion.TypeMapping?.Converter == null
                ? conversion.Operand
                : value;
}
