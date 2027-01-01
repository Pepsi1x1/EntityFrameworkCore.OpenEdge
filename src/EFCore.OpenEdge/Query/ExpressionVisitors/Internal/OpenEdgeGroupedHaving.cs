#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Applies filters that OpenEdge cannot evaluate inside a joined query's HAVING clause.</summary>
internal sealed class OpenEdgeGroupedHaving : ExpressionVisitor
{
    private const string GROUPS = "oe_groups";
    private IReadOnlyList<TableExpressionBase> _tables = [];
    private bool _local = true;

    internal static SelectExpression Rewrite(SelectExpression select)
    {
        if (select is not
            {
                Tables: [TableExpression, PredicateJoinExpressionBase, ..], GroupBy: [ColumnExpression key],
                Having: { } having, Orderings.Count: 0, IsDistinct: false, Limit: null, Offset: null, Projection.Count: > 0
            } || ContainsAlias(select.Tables, GROUPS))
        {
            return select;
        }

        // Compute each group exactly once. Keep every input join, including
        // optional navigations that may contribute nulls or duplicate rows.
        List<ProjectionExpression> values = [];
        ProjectionExpression[] projections = new ProjectionExpression[select.Projection.Count];
        ColumnExpression? groupKey = null;
        SqlExpression predicate = having;
        for (int i = 0; i < projections.Length; i++)
        {
            ProjectionExpression projection = select.Projection[i];
            SqlExpression item = projection.Expression;
            if (!key.Equals(item) && item is not SqlFunctionExpression
                { IsBuiltIn: true, Name: "COUNT" or "MIN" or "MAX" or "SUM" or "AVG" })
            {
                return select;
            }

            ColumnExpression value = Expose(values, item);
            projections[i] = projection.Update(value);
            if (key.Equals(item))
            {
                groupKey = value;
            }
            else if (item is SqlFunctionExpression { Arguments: [CaseExpression] })
            {
                // OpenEdge treats the guard's columns as ungrouped in HAVING.
                predicate = Rebind(predicate, item, value);
            }
        }

        if (ReferenceEquals(predicate, having))
        {
            groupKey ??= Expose(values, key);
            if (RebindScalar(having, key, groupKey) is not { } filter)
            {
                return select;
            }

            predicate = filter;
        }
        else if (!OpenEdgeAggregateScope.IsLocal(predicate, GROUPS))
        {
            return select;
        }

        SelectExpression grouped = select.Update(select.Tables, select.Predicate, select.GroupBy, null, values, [], null, null);
        return IsLocal(grouped)
            ? select.Update([grouped.WithAlias(GROUPS)], predicate, [], null, projections, [], null, null)
            : select;
    }

    private static ColumnExpression Expose(List<ProjectionExpression> values, SqlExpression item)
    {
        string name = $"oe_value{values.Count}";
        values.Add(new ProjectionExpression(item, name));
        bool nullable = item is ColumnExpression { IsNullable: true } or SqlFunctionExpression { IsNullable: true };
        return new ColumnExpression(name, GROUPS, item.Type, item.TypeMapping, nullable);
    }

    private static SqlExpression? RebindScalar(SqlExpression having, ColumnExpression key, ColumnExpression value)
    {
        if (having is not SqlBinaryExpression
            {
                Left: ScalarSubqueryExpression scalar, Right: SqlConstantExpression or SqlParameterExpression
            } comparison || scalar.Subquery is not
            {
                Predicate: { } filter, IsDistinct: false, GroupBy.Count: 0, Having: null, Orderings.Count: 0, Offset: null, Limit: null,
                Projection: [{ Expression: SqlFunctionExpression { IsBuiltIn: true, Name: "MIN" or "MAX" } }]
            } child || OpenEdgeGroupedKey.MatchKey(filter, key) is not { } inner
            || !ContainsAlias(child.Tables, inner.TableAlias) || ContainsAlias(child.Tables, key.TableAlias)
            || ContainsAlias(child.Tables, GROUPS))
        {
            return null;
        }

        // The only reference to the group must be the matched key. Rebind it in
        // the original predicate to preserve EF's null equality compensation.
        SelectExpression local = child.Update(child.Tables, null, [], null, child.Projection, [], null, null);
        if (!IsLocal(local))
        {
            return null;
        }

        SqlExpression predicate = Rebind(filter, key, value);
        SelectExpression result = child.Update(child.Tables, predicate, [], null, child.Projection, [], null, null);
        return comparison.Update(scalar.Update(result), comparison.Right);
    }

    // EF can construct separate instances of the same aggregate for SELECT
    // and HAVING. Match the entire expression without entering nested queries.
    private static SqlExpression Rebind(SqlExpression expression, SqlExpression original, ColumnExpression value)
        => expression switch
        {
            SqlBinaryExpression binary => binary.Update(Rebind(binary.Left, original, value), Rebind(binary.Right, original, value)),
            SqlUnaryExpression unary => unary.Update(Rebind(unary.Operand, original, value)),
            _ => expression.Equals(original) ? value : expression
        };

    private static bool IsLocal(SelectExpression query)
    {
        OpenEdgeGroupedHaving visitor = new OpenEdgeGroupedHaving();
        visitor.Visit(query);
        return visitor._local;
    }

    private static bool ContainsAlias(IReadOnlyList<TableExpressionBase> tables, string alias)
        => tables.Any(table => string.Equals(table is JoinExpressionBase join ? join.Table.Alias : table.Alias,
            alias, StringComparison.OrdinalIgnoreCase));

    protected override Expression VisitExtension(Expression node)
    {
        if (node is SelectExpression select)
        {
            IReadOnlyList<TableExpressionBase> previous = this._tables;
            this._tables = select.Tables;
            base.VisitExtension(select);
            this._tables = previous;
        }
        else if (node is ColumnExpression column)
        {
            this._local &= ContainsAlias(this._tables, column.TableAlias);
        }
        else if (this._local)
        {
            base.VisitExtension(node);
        }

        return node;
    }
}
