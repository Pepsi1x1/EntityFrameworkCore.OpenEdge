#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Returns each row present only in the first operand of a set difference.</summary>
internal static class OpenEdgeExcept
{
    private const string ROWS = "oe_rows";

    internal static TableExpressionBase Rewrite(
        ExceptExpression difference, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        SelectExpression first = difference.Source1;
        SelectExpression second = difference.Source2;
        if (!difference.IsDistinct || first.Projection.Count != second.Projection.Count
            || first.Projection.Count == 0)
        {
            return difference;
        }

        HashSet<string> aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<ProjectionExpression> output = new List<ProjectionExpression>(first.Projection.Count);
        List<SqlExpression> keys = new List<SqlExpression>(first.Projection.Count);
        foreach (ProjectionExpression item in first.Projection)
        {
            if (item.Alias.Length == 0 || !aliases.Add(item.Alias))
            {
                return difference;
            }

            SqlExpression value = item.Expression;
            ColumnExpression key = new ColumnExpression(item.Alias, ROWS, value.Type, value.TypeMapping, nullable: true);
            output.Add(item.Update(key));
            keys.Add(key);
        }

        // GROUP BY gives nulls set equality. OpenEdge can lose matches when
        // correlated equalities are expanded into OR pairs for nullable columns.
        string marker = "oe_side";
        while (aliases.Contains(marker) || second.Projection.Any(item =>
            string.Equals(item.Alias, marker, StringComparison.OrdinalIgnoreCase)))
        {
            marker += "_";
        }

        RelationalTypeMapping integer = mappings.GetMapping(typeof(int));
        SqlExpression zero = sql.Constant(0, integer);
        SqlExpression one = sql.Constant(1, integer);
        SelectExpression left = Mark(first, zero, marker);
        SelectExpression right = Mark(second, one, marker);
        UnionExpression rows = new UnionExpression(ROWS, left, right, distinct: false);
        ColumnExpression side = new ColumnExpression(marker, ROWS, typeof(int), integer, nullable: false);
        SqlExpression maximum = sql.Function("MAX", [side], false, [false], typeof(int), integer);
        SqlExpression onlyLeft = sql.Equal(maximum, zero);
        SelectExpression result = first.Update([rows], null, keys, onlyLeft, output, [], null, null);
        result.IsDistinct = false;
        return result.WithAlias(difference.Alias);
    }

    private static SelectExpression Mark(SelectExpression source, SqlExpression side, string marker)
    {
        // A constant within each operand preserves its own DISTINCT, grouping and paging.
        ProjectionExpression branch = new ProjectionExpression(side, marker);
        return source.Update(source.Tables, source.Predicate, source.GroupBy, source.Having,
            [.. source.Projection, branch], source.Orderings, source.Offset, source.Limit);
    }
}
