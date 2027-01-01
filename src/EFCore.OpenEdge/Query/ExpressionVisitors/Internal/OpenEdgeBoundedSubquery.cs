#nullable enable

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Evaluates row presence independently of OpenEdge's scalar and EXISTS page handling.</summary>
internal static class OpenEdgeBoundedSubquery
{
    internal static SqlExpression Rewrite(ExistsExpression exists, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        SelectExpression source = exists.Subquery;
        // DefaultIfEmpty starts with an unfiltered, single-row SELECT. Its LEFT
        // JOIN always has at least one row, even when the right side is empty.
        if (source is
            {
                Tables: [SelectExpression
                {
                    Tables.Count: 0, Predicate: null, Having: null, GroupBy.Count: 0, Offset: null, Limit: null
                }, LeftJoinExpression],
                Predicate: null, Having: null, GroupBy.Count: 0, Offset: null, Limit: null, Projection.Count: 0
            })
        {
            SqlExpression one = sql.Constant(1);
            return sql.Equal(one, one);
        }

        if (source is not
            {
                Tables: [TableExpression], GroupBy.Count: 0, Having: null, IsDistinct: false, Projection.Count: 0,
                Offset: SqlConstantExpression { Value: int offset and >= 0 } start,
                Limit: null or SqlConstantExpression { Value: int and > 0 }
            })
        {
            return exists;
        }

        // A nonempty slice exists exactly when the input has more rows than
        // the offset. Keep any outer references inside the original predicate.
        RelationalTypeMapping number = mappings.GetMapping(typeof(long));
        SqlExpression count = sql.Function("COUNT", [sql.Fragment("*")], false, [false], typeof(long), number);
        ProjectionExpression total = new ProjectionExpression(count, string.Empty);
        SelectExpression result = source.Update(source.Tables, source.Predicate, [], null, [total], [], null, null);
        ScalarSubqueryExpression rows = new ScalarSubqueryExpression(result);
        SqlExpression skipped = sql.Constant((long)offset, start.IsSensitive, number);
        return sql.GreaterThan(sql.Coalesce(rows, sql.Constant(0L, number)), skipped);
    }

    internal static SqlExpression Rewrite(SqlUnaryExpression comparison, ISqlExpressionFactory sql)
    {
        if (comparison.Operand is not ScalarSubqueryExpression
            {
                Subquery:
                {
                    Tables: [TableExpression table], GroupBy.Count: 0, Having: null, IsDistinct: false,
                    Offset: null, Limit: SqlConstantExpression { Value: 1 },
                    Projection: [{ Expression: ColumnExpression value }]
                } source
            }
            || value.TableAlias != table.Alias
            || value.IsNullable && !RequiresValue(source.Predicate, value))
        {
            return comparison;
        }

        // A scalar FETCH can lose the outer row when the inner query is empty.
        // Test presence only if every candidate row must project a non-null value.
        SelectExpression query = source.Update(source.Tables, source.Predicate, [], null, [], [], null, null);
        SqlExpression any = sql.Exists(query);
        return comparison.OperatorType == ExpressionType.Equal ? sql.Not(any) : any;
    }

    private static bool RequiresValue(SqlExpression? predicate, ColumnExpression value)
        => predicate switch
        {
            SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } both
                => RequiresValue(both.Left, value) || RequiresValue(both.Right, value),
            SqlBinaryExpression { OperatorType: ExpressionType.Equal } equal
                => value.Equals(equal.Left) || value.Equals(equal.Right),
            SqlUnaryExpression { OperatorType: ExpressionType.NotEqual } check => value.Equals(check.Operand),
            _ => false
        };
}
