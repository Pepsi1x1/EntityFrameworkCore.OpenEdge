#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Aggregates each child set separately so OpenEdge never has to nest aggregate functions.</summary>
internal static class OpenEdgeNestedAggregate
{
    private const string VALUE_COLUMN = "oe_value";

    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        // A correlated SUM in a filter can silently eliminate a parent with
        // no children before its zero fallback is evaluated. Join the grouped
        // values and keep the fallback in the original comparison.
        if (select is
            {
                Tables: [TableExpression table], GroupBy.Count: 0, Having: null, IsDistinct: false,
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal or ExpressionType.NotEqual or ExpressionType.LessThan
                        or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
                } comparison
            }
            && FindScalar(comparison, table.Alias) is { Subquery.Projection: [{ Expression: SqlFunctionExpression
                {
                    Name: "COALESCE", IsBuiltIn: true,
                    Arguments: [SqlFunctionExpression { Name: "SUM", IsBuiltIn: true }, SqlConstantExpression]
                } }] }
            && Lift(comparison, table.Alias, sql) is { Join: LeftJoinExpression } predicate)
        {
            return select.Update([table, predicate.Join], predicate.Value, [], null,
                select.Projection, select.Orderings, select.Offset, select.Limit);
        }

        if (select.Orderings.Count != 0)
        {
            return RewriteOrdering(select, sql);
        }

        if (select.Tables.Count > 1)
        {
            return RewriteJoinedCount(select, sql);
        }

        // Start at the outer aggregate. A correlated scalar visited earlier by the
        // postprocessor still needs its filter for the parent's grouping keys.
        if (!IsSingleProjection(select) || select.Tables[0].Alias is not { } alias
            || select.Predicate != null && !OpenEdgeAggregateScope.IsLocal(select.Predicate, alias))
        {
            return select;
        }

        ProjectionExpression projection = select.Projection[0];
        // A projected SUM of child maxima has no aggregate at the root. Lift
        // the entire correlated result so each level groups by its own keys.
        SqlExpression? argument = GetAggregate(projection.Expression) is { Arguments: [SqlExpression input] }
            ? input
            : HasNestedAggregate(projection.Expression, alias) ? projection.Expression : null;
        if (argument == null || Lift(argument, alias, sql) is not { } lifted)
        {
            return select;
        }

        SqlExpression result = (SqlExpression)ReplacingExpressionVisitor.Replace(argument, lifted.Value, projection.Expression);
        return select.Update([select.Tables[0], lifted.Join], select.Predicate, [], null,
            [projection.Update(result)], [], null, null);
    }

    private static SelectExpression RewriteJoinedCount(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Tables[0].Alias is not { } parent || select.IsDistinct || select.GroupBy.Count != 0
            || select.Having != null || select.Limit != null || select.Offset != null)
        {
            return select;
        }

        // OpenEdge can null out a count on the principal when an unrelated
        // joined row is missing. Group the children by their correlation key
        // before joining so each principal still sees its actual count.
        for (int i = 0; i < select.Projection.Count; i++)
        {
            if (select.Projection[i].Expression is not SqlFunctionExpression
                {
                    IsBuiltIn: true, Name: "COALESCE",
                    Arguments: [ScalarSubqueryExpression { Subquery.Projection:
                        [{ Expression: SqlFunctionExpression { Name: "COUNT", IsBuiltIn: true } }] } scalar,
                        SqlConstantExpression { Value: 0 or 0L }]
                }
                || Lift(scalar, parent, sql) is not { Join: LeftJoinExpression join } lifted
                || select.Tables.OfType<JoinExpressionBase>().Any(existing =>
                    string.Equals(existing.Table.Alias, join.Table.Alias, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            ProjectionExpression[] projections = [.. select.Projection];
            projections[i] = projections[i].Update(lifted.Value);
            return select.Update([.. select.Tables, join], select.Predicate, [], null, projections, [], null, null);
        }

        return select;
    }

    private static SelectExpression RewriteOrdering(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Tables is not [TableExpression or SelectExpression, ..]
            || select.IsDistinct || select.GroupBy.Count != 0 || select.Having != null)
        {
            return select;
        }

        for (int index = 0; index < select.Orderings.Count; index++)
        {
            OrderingExpression ordering = select.Orderings[index];
            SqlExpression key = ordering.Expression;
            int ordinal = 0;
            if (key is SqlFragmentExpression fragment)
            {
                // OpenEdgeOrdering uses a projected ordinal for a computed key.
                // Inside a scalar subquery the key is still in ORDER BY directly.
                if (!int.TryParse(fragment.Sql, NumberStyles.None, CultureInfo.InvariantCulture, out ordinal)
                    || ordinal <= 0 || ordinal > select.Projection.Count)
                {
                    continue;
                }

                key = select.Projection[ordinal - 1].Expression;
            }

            if (LiftOrderingKey(select, key, sql) is not { } lifted)
            {
                continue;
            }

            ProjectionExpression[] projections = [.. select.Projection];
            OrderingExpression[] orderings = [.. select.Orderings];
            if (ordinal > 0)
            {
                projections[ordinal - 1] = projections[ordinal - 1].Update(lifted.Value);
            }
            else
            {
                orderings[index] = ordering.Update(lifted.Value);
            }

            return select.Update([.. select.Tables, lifted.Join], select.Predicate, [], null,
                projections, OpenEdgeOrdering.CompleteJoinedOrder(select, orderings), select.Offset, select.Limit);
        }

        return select;
    }

    private static (JoinExpressionBase Join, SqlExpression Value)? LiftOrderingKey(
        SelectExpression select, SqlExpression key, ISqlExpressionFactory sql)
    {
        if (select.Tables.Count == 1)
        {
            return select.Tables[0].Alias is { } single ? Lift(key, single, sql) : null;
        }

        if (key is not SqlFunctionExpression
            {
                Name: "COALESCE", IsBuiltIn: true,
                Arguments: [ScalarSubqueryExpression { Subquery.Projection:
                    [{ Expression: SqlFunctionExpression { Name: "COUNT", IsBuiltIn: true } }] } count,
                    SqlConstantExpression { Value: 0 or 0L }]
            })
        {
            return null;
        }

        foreach (TableExpressionBase source in select.Tables)
        {
            TableExpressionBase parent = source is JoinExpressionBase join ? join.Table : source;
            if (parent.Alias is not { } alias || Lift(count, alias, sql) is not { } lifted)
            {
                continue;
            }

            if (lifted.Join is LeftJoinExpression
                && !select.Tables.Any(existing => string.Equals(
                    existing is JoinExpressionBase other ? other.Table.Alias : existing.Alias,
                    lifted.Join.Table.Alias, StringComparison.OrdinalIgnoreCase)))
            {
                return lifted;
            }
        }

        return null;
    }

    private static (JoinExpressionBase Join, SqlExpression Value)? Lift(
        SqlExpression argument, string parentAlias, ISqlExpressionFactory sql)
    {
        argument = NormalizeGuardedKey(argument, parentAlias, sql);
        if (FindScalar(argument, parentAlias) is not { } scalar
            || OpenEdgeOrderedScalar.FirstKey(scalar, sql) is not ScalarSubqueryExpression normalized)
        {
            return null;
        }

        SelectExpression child = normalized.Subquery;
        if (!IsSingleProjection(child) || child.Tables[0] is not { Alias: not null } source || !CanGroup(source)
            || string.Equals(source.Alias, parentAlias, StringComparison.OrdinalIgnoreCase)
            || GetAggregate(child.Projection[0].Expression) is not { Arguments: [SqlExpression input] } aggregate)
        {
            return null;
        }

        // Only equality correlations can be partitioned this way. In particular,
        // a disjunction involving a parent column must stay in its original scope.
        string alias = string.Equals(parentAlias, "oe_totals", StringComparison.OrdinalIgnoreCase) ? "oe_sums" : "oe_totals";
        List<SqlExpression> keys = new List<SqlExpression>();
        List<ProjectionExpression> projections = new List<ProjectionExpression>();
        SqlExpression? on = null;
        SqlExpression? filter = null;
        if (child.Predicate != null)
        {
            foreach (SqlExpression term in Conjuncts(child.Predicate))
            {
                if (OpenEdgeAggregateScope.IsLocal(term, source.Alias))
                {
                    filter = filter == null ? term : sql.AndAlso(filter, term);
                    continue;
                }

                // A nullable navigation guard belongs in ON, so a missing
                // parent produces an empty child group without losing its row.
                if (term is SqlUnaryExpression
                    {
                        OperatorType: ExpressionType.NotEqual, Operand: { } guarded
                    } && OpenEdgeAggregateScope.SourceAlias(guarded) == parentAlias)
                {
                    on = on == null ? term : sql.AndAlso(on, term);
                    continue;
                }

                if (term is not SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.Equal, Left: { } left, Right: { } right
                    } equality)
                {
                    return null;
                }

                bool parentOnLeft = OpenEdgeAggregateScope.SourceAlias(left) == parentAlias;
                SqlExpression parent = parentOnLeft ? left : right;
                if ((parentOnLeft ? right : left) is not ColumnExpression key
                    || key.TableAlias != source.Alias || OpenEdgeAggregateScope.SourceAlias(parent) != parentAlias
                    || key.Type == typeof(bool))
                {
                    return null;
                }

                int index = keys.IndexOf(key);
                if (index < 0)
                {
                    index = keys.Count;
                    keys.Add(key);
                    projections.Add(new ProjectionExpression(key, $"oe_key_{index}"));
                }

                ColumnExpression projected = new ColumnExpression(projections[index].Alias, alias, key.Type, key.TypeMapping, key.IsNullable);
                SqlExpression joinKey = left == key ? equality.Update(projected, parent) : equality.Update(parent, projected);
                on = on == null ? joinKey : sql.AndAlso(on, joinKey);
            }
        }

        IReadOnlyList<TableExpressionBase> tables = child.Tables;
        SqlFunctionExpression value = aggregate;
        if (!OpenEdgeAggregateScope.IsLocal(input, source.Alias))
        {
            if (Lift(input, source.Alias, sql) is not { } nested)
            {
                return null;
            }

            tables = [source, nested.Join];
            value = aggregate.Update(null, [nested.Value]);
        }

        projections.Add(new ProjectionExpression(value, VALUE_COLUMN));
        SelectExpression grouped = child.Update(tables, filter, keys, null, projections, [], null, null);
        grouped = grouped.WithAlias(alias);

        // An aggregate without keys always has one row. A missing group, however,
        // requires an outer join and the original SUM default outside that join.
        JoinExpressionBase join = on == null ? new CrossJoinExpression(grouped) : new LeftJoinExpression(grouped, on);
        SqlExpression column = new ColumnExpression(VALUE_COLUMN, alias, aggregate.Type, aggregate.TypeMapping, true);
        if (on != null && aggregate.Name == "COUNT")
        {
            SqlExpression zero = aggregate.Type == typeof(long)
                ? sql.Constant(0L, aggregate.TypeMapping)
                : sql.Constant(0, aggregate.TypeMapping);
            column = sql.Coalesce(column, zero);
        }

        SqlExpression replacement = (SqlExpression)ReplacingExpressionVisitor.Replace(aggregate, column, child.Projection[0].Expression);
        SqlExpression result = (SqlExpression)ReplacingExpressionVisitor.Replace(scalar, replacement, argument);
        return (join, result);
    }

    private static SqlExpression NormalizeGuardedKey(SqlExpression argument, string parent, ISqlExpressionFactory sql)
    {
        if (argument is not CaseExpression
            {
                Operand: null, ElseResult: SqlConstantExpression fallback,
                WhenClauses: [{ Test: ExistsExpression guard, Result: ScalarSubqueryExpression first }]
            }
            || guard.Subquery is not
            {
                Tables: [TableExpression tested], GroupBy.Count: 0, Having: null, Limit: null, Offset: null,
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                }
            }
            || first.Subquery is not
            {
                Tables: [TableExpression selected],
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression otherLeft, Right: ColumnExpression otherRight
                }
            }
            || tested.Table != selected.Table || tested.Alias == parent || selected.Alias == parent
            || !SameColumn(left, otherLeft) || !SameColumn(right, otherRight))
        {
            return argument;
        }

        // FirstKey returns MIN/MAX only for a non-nullable first sort key.
        // That aggregate is null exactly when the same child set is empty.
        SqlExpression extremum = OpenEdgeOrderedScalar.FirstKey(first, sql);
        return ReferenceEquals(extremum, first) ? argument : sql.Coalesce(extremum, fallback);

        bool SameColumn(ColumnExpression test, ColumnExpression value)
            => test.TableAlias == parent
                ? test.Equals(value)
                : test.TableAlias == tested.Alias && value.TableAlias == selected.Alias && test.Name == value.Name;
    }

    private static bool HasNestedAggregate(SqlExpression expression, string alias)
        => FindScalar(expression, alias) is
            { Subquery: { Tables: [{ Alias: { } child }], Projection: [ProjectionExpression result] } }
            && GetAggregate(result.Expression) is { Arguments: [SqlExpression input] }
            && FindScalar(input, child) != null;

    private static bool CanGroup(TableExpressionBase source)
        // Join the totals to the complete UNION ALL. A child matching both
        // branches must contribute twice. Neither branch can refer to a parent.
        => source is TableExpression || source is UnionExpression { IsDistinct: false } union
            && IsLocalBranch(union.Source1) && IsLocalBranch(union.Source2);

    private static bool IsLocalBranch(SelectExpression branch)
        => branch is
            {
                Tables: [TableExpression table], GroupBy.Count: 0, Having: null,
                Orderings.Count: 0, Offset: null, Limit: null
            }
            && (branch.Predicate == null || OpenEdgeAggregateScope.IsLocal(branch.Predicate, table.Alias))
            && branch.Projection.All(item => OpenEdgeAggregateScope.IsLocal(item.Expression, table.Alias));

    private static bool IsSingleProjection(SelectExpression select)
        => select.Tables is [TableExpression or SelectExpression or UnionExpression] && select.Projection.Count == 1
            && !select.IsDistinct && select.GroupBy.Count == 0 && select.Having == null
            && select.Orderings.Count == 0 && select.Offset == null && select.Limit == null;

    private static SqlFunctionExpression? GetAggregate(SqlExpression expression)
        => expression switch
        {
            SqlFunctionExpression { IsBuiltIn: true, Name: "SUM" or "MIN" or "MAX" or "AVG" or "COUNT" } aggregate => aggregate,
            SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: [SqlExpression value, SqlConstantExpression] }
                => GetAggregate(value),
            SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast => GetAggregate(cast.Operand),
            _ => null
        };

    private static ScalarSubqueryExpression? FindScalar(SqlExpression expression, string alias)
        => expression switch
        {
            ScalarSubqueryExpression scalar => scalar,
            SqlUnaryExpression { OperatorType: ExpressionType.Convert or ExpressionType.Negate } unary => FindScalar(unary.Operand, alias),
            SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: [SqlExpression value, SqlConstantExpression] }
                => FindScalar(value, alias),
            SqlBinaryExpression binary when OpenEdgeAggregateScope.IsLocal(binary.Left, alias) => FindScalar(binary.Right, alias),
            SqlBinaryExpression binary when OpenEdgeAggregateScope.IsLocal(binary.Right, alias) => FindScalar(binary.Left, alias),
            _ => null
        };

    private static IEnumerable<SqlExpression> Conjuncts(SqlExpression expression)
        => expression is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } binary
            ? Conjuncts(binary.Left).Concat(Conjuncts(binary.Right))
            : [expression];
}
