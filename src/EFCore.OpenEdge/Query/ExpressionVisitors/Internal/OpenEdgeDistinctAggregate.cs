#nullable enable

using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Isolates each distinct aggregate input in a grouped derived table.</summary>
internal sealed class OpenEdgeDistinctAggregate(
    SelectExpression source, ColumnExpression key, ISqlExpressionFactory sql) : ExpressionVisitor
{
    private const string KEY = "oe_key";
    private const string VALUE = "oe_value";
    private const string INPUT = "oe_input";
    private readonly Dictionary<SqlExpression, AggregateSet> sets = [];

    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select is not
            {
                Tables: [TableExpression table], GroupBy: [ColumnExpression key], Having: null,
                Orderings.Count: 0, Offset: null, Limit: null, IsDistinct: false
            }
            || key.TableAlias != table.Alias
            || select.Predicate != null && !OpenEdgeAggregateScope.IsLocal(select.Predicate, table.Alias))
        {
            return select;
        }

        OpenEdgeDistinctAggregate visitor = new OpenEdgeDistinctAggregate(select, key, sql);
        ProjectionExpression[]? projections = null;
        for (int index = 0; index < select.Projection.Count; index++)
        {
            ProjectionExpression original = select.Projection[index];
            if (visitor.Visit(original) is ProjectionExpression rewritten && rewritten != original)
            {
                projections ??= [.. select.Projection];
                projections[index] = rewritten;
            }
        }

        if (projections == null)
        {
            return select;
        }

        List<TableExpressionBase> tables = [table];
        foreach (KeyValuePair<SqlExpression, AggregateSet> entry in visitor.sets)
        {
            tables.Add(visitor.Join(entry.Key, entry.Value));
        }

        return select.Update(tables, select.Predicate, select.GroupBy, null, projections, [], null, null);
    }

    protected override Expression VisitExtension(Expression node)
    {
        if (node is SelectExpression)
        {
            return node;
        }

        if (node is not SqlFunctionExpression
            {
                IsBuiltIn: true, Name: "AVG" or "COUNT" or "SUM" or "MIN" or "MAX",
                Arguments: [DistinctExpression { Operand: { } input }]
            } aggregate || !OpenEdgeAggregateScope.IsLocal(input, key.TableAlias)
            || input is not (ColumnExpression or SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: ColumnExpression }))
        {
            return base.VisitExtension(node);
        }

        // A single-table scan cannot duplicate its primary key. Int32 to
        // Double is exact, including the conversion EF adds for Average.
        SqlExpression original = input is SqlUnaryExpression { Operand: ColumnExpression column }
            && column.Type == typeof(int) && input.Type == typeof(double) ? column : input;
        if (aggregate.Name is "MIN" or "MAX"
            || original is ColumnExpression unique
                && source.Tables[0] is TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn primary] } }
                && unique.Name == primary.Name)
        {
            return aggregate.Update(null, [input]);
        }

        if (!this.sets.TryGetValue(input, out AggregateSet? set))
        {
            string alias = $"oe_set{this.sets.Count}";
            set = new AggregateSet(alias == key.TableAlias ? alias + "_inner" : alias);
            this.sets.Add(input, set);
        }

        ColumnExpression argument = new ColumnExpression(VALUE, INPUT, input.Type, input.TypeMapping, true);
        string name = $"oe_agg{set.Results.Count}";
        set.Results.Add(new ProjectionExpression(aggregate.Update(null, [argument]), name));

        // Each grouped input contributes exactly one row per original key. MAX
        // reads its one value without changing the cardinality of other aggregates.
        ColumnExpression value = new ColumnExpression(name, set.Alias, aggregate.Type, aggregate.TypeMapping, true);
        return sql.Function("MAX", [value], aggregate.IsNullable, [false], aggregate.Type, aggregate.TypeMapping);
    }

    private InnerJoinExpression Join(SqlExpression input, AggregateSet set)
    {
        // OpenEdge accepts one DISTINCT aggregate per SELECT and only on a
        // column. Group by the evaluated input first, preserving SQL nulls.
        ProjectionExpression part = new ProjectionExpression(key, KEY);
        ProjectionExpression value = new ProjectionExpression(input, VALUE);
        SelectExpression unique = source.Update(source.Tables, source.Predicate,
            key.Equals(input) ? [key] : [key, input], null, [part, value], [], null, null);
        ColumnExpression group = new ColumnExpression(KEY, INPUT, key.Type, key.TypeMapping, key.IsNullable);
        SelectExpression totals = source.Update([unique.WithAlias(INPUT)], null, [group], null,
            [part.Update(group), .. set.Results], [], null, null);
        ColumnExpression other = new ColumnExpression(KEY, set.Alias, key.Type, key.TypeMapping, key.IsNullable);
        SqlExpression on = sql.Equal(key, other);
        if (key.IsNullable)
        {
            on = sql.OrElse(on, sql.AndAlso(sql.IsNull(key), sql.IsNull(other)));
        }

        return new InnerJoinExpression(totals.WithAlias(set.Alias), on);
    }

    private sealed class AggregateSet(string alias)
    {
        internal string Alias { get; } = alias;

        internal List<ProjectionExpression> Results { get; } = [];
    }
}
