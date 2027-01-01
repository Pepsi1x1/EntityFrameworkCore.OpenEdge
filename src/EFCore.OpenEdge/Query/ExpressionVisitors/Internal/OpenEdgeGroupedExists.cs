#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Evaluates grouped Any and All over the final set of groups.</summary>
internal static class OpenEdgeGroupedExists
{
    internal static SqlExpression Rewrite(ExistsExpression exists, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        SelectExpression source = exists.Subquery;
        if (source.Tables is not [TableExpression table] || source.GroupBy.Count == 0 || source.IsDistinct
            || source.Offset != null || source.Limit != null || source.Orderings.Count != 0 || source.Projection.Count != 0
            || !source.GroupBy.All(key => OpenEdgeAggregateScope.IsLocal(key, table.Alias))
            || source.Predicate != null && !OpenEdgeAggregateScope.IsLocal(source.Predicate, table.Alias)
            || source.Having != null && !OpenEdgeAggregateScope.IsLocal(source.Having, table.Alias, allowAggregates: true))
        {
            return exists;
        }

        // OpenEdge pushes GROUP BY through EXISTS inside CASE, producing several
        // scalar rows. Count the qualifying groups in a separate query instead.
        RelationalTypeMapping number = mappings.GetMapping(typeof(long));
        SqlExpression one = sql.Constant(1L, number);
        ProjectionExpression marker = new ProjectionExpression(one, "oe_row");
        SelectExpression grouped = source.Update(source.Tables, source.Predicate, source.GroupBy,
            source.Having, [marker], [], null, null);
        SqlExpression star = sql.Fragment("*");
        SqlExpression count = sql.Function("COUNT", [star], false, [false], typeof(long), number);
        ProjectionExpression total = new ProjectionExpression(count, string.Empty);
        SelectExpression result = source.Update([grouped.WithAlias("oe_groups")], null, [], null, [total], [], null, null);
        ScalarSubqueryExpression rows = new ScalarSubqueryExpression(result);
        SqlExpression zero = sql.Constant(0L, number);
        return sql.GreaterThan(rows, zero);
    }
}
