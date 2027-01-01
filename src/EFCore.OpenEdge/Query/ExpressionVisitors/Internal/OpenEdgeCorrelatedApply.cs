#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Turns unpaged collection APPLYs into joins, including correlations to preceding optional joins.</summary>
internal static class OpenEdgeCorrelatedApply
{
    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (!select.Tables.Any(source => source is OuterApplyExpression or CrossApplyExpression))
        {
            return select;
        }

        HashSet<string> parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < select.Tables.Count; index++)
        {
            TableExpressionBase source = select.Tables[index];
            TableExpressionBase table = source is JoinExpressionBase join ? join.Table : source;
            if (table.Alias == null || parents.Contains(table.Alias))
            {
                break;
            }

            if (source is OuterApplyExpression or CrossApplyExpression && table is UnionExpression union
                && OpenEdgeScalarCorrelation.ExtractUnion(union, select, sql, allowExtraColumn: true) is { } partition
                && IsLocal(partition.Predicate, new HashSet<string>(parents, parents.Comparer) { union.Alias }))
            {
                // Each added equality key is constant within a parent's rows.
                // Keep it in both arms so UNION removes duplicates per parent.
                TableExpressionBase[] tables = [.. select.Tables];
                tables[index] = source is OuterApplyExpression
                    ? new LeftJoinExpression(partition.Rows, partition.Predicate)
                    : new InnerJoinExpression(partition.Rows, partition.Predicate);
                select = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
                    select.Projection, select.Orderings, select.Offset, select.Limit);
            }
            else if (source is OuterApplyExpression or CrossApplyExpression && table is SelectExpression
                {
                    Tables: [{ Alias: { } child } first, ..],
                    Limit: null, Offset: null, Having: null, Orderings.Count: 0
                } collection && !parents.Contains(child))
            {
                if (!IsIndependentSource(first) && first is SelectExpression input)
                {
                    collection = LiftInputPredicate(collection, input, parents, sql);
                }

                if (IsIndependentSource(collection.Tables[0]))
                {
                    select = RewriteCollection(select, index, collection, child, parents, sql);
                }
            }

            parents.Add(table.Alias);
        }

        return select;
    }

    private static SelectExpression LiftInputPredicate(SelectExpression collection, SelectExpression input,
        HashSet<string> parents, ISqlExpressionFactory sql)
    {
        if (input is not
            {
                Alias: { } alias, Tables: [{ Alias: { } child } first], Predicate: { } predicate,
                Limit: null, Offset: null, Orderings.Count: 0, GroupBy.Count: 0, Having: null
            } || parents.Contains(child) || !IsIndependentSource(first))
        {
            return collection;
        }

        // A grouping over a computed key first projects it in a derived table.
        // Carry equality keys through that projection so the next level can
        // partition by parent. This also preserves DISTINCT within each parent.
        HashSet<string> locals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { child };
        List<ProjectionExpression> projections = [.. input.Projection];
        OpenEdgeApplyJoinColumns columns = new OpenEdgeApplyJoinColumns(alias, locals, projections);
        SqlExpression? filter = null;
        SqlExpression? lifted = null;
        foreach (SqlExpression term in Conjuncts(predicate))
        {
            if (IsLocal(term, locals))
            {
                filter = filter == null ? term : sql.AndAlso(filter, term);
                continue;
            }

            if (PartitionKey(term, locals, parents, sql) == null)
            {
                return collection;
            }

            SqlExpression match = (SqlExpression)columns.Visit(term);
            lifted = lifted == null ? match : sql.AndAlso(lifted, match);
        }

        if (lifted == null)
        {
            return collection;
        }

        TableExpressionBase[] tables = [.. collection.Tables];
        tables[0] = input.Update(input.Tables, filter, [], null, projections, [], null, null);
        SqlExpression outer = collection.Predicate == null ? lifted : sql.AndAlso(collection.Predicate, lifted);
        return collection.Update(tables, outer, collection.GroupBy, null, collection.Projection, [], null, null);
    }

    private static SelectExpression RewriteCollection(SelectExpression select, int index, SelectExpression collection,
        string child, HashSet<string> parents, ISqlExpressionFactory sql)
    {
        if (collection.Alias is not string alias)
        {
            return select;
        }

        bool grouped = collection.GroupBy.Count > 0;
        bool optional = select.Tables[index] is OuterApplyExpression;
        List<ProjectionExpression> projections = new List<ProjectionExpression>();
        Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> locals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { child };
        collection = OpenEdgeNestedProjection.Lift(collection, parents, sql);
        collection = LiftInnerJoins(collection, locals, parents, sql);

        if (!AreJoinsLocal(collection, locals, parents)
            || collection.GroupBy.Any(key => !IsLocal(key, locals)))
        {
            return select;
        }

        foreach (ProjectionExpression projection in collection.Projection)
        {
            if (projection.Expression is CaseExpression
                {
                    Operand: null, ElseResult: null,
                    WhenClauses: [{ Test: SqlUnaryExpression { OperatorType: ExpressionType.NotEqual,
                        Operand: ColumnExpression presence }, Result: ColumnExpression ancestor }]
                } && parents.Contains(ancestor.TableAlias) && locals.Contains(presence.TableAlias))
            {
                if (collection.IsDistinct)
                {
                    // A varying marker could distinguish equal ancestor values.
                    return select;
                }

                // A nested optional join has already marked an absent child.
                // Carry that marker through this scope, including an absent parent.
                projections.Add(projection.Update(presence));
                ColumnExpression marker = new ColumnExpression(projection.Alias, alias,
                    presence.Type, presence.TypeMapping, true);
                lifted.Add(projection.Alias, sql.Case([new CaseWhenClause(sql.IsNotNull(marker), ancestor)], null));
            }
            else if (projection.Expression is ColumnExpression column && parents.Contains(column.TableAlias))
            {
                // A value taken from the parent is available outside the join. In an
                // OUTER APPLY the entire projection is null when there was no child.
                SqlExpression one = sql.ApplyDefaultTypeMapping(sql.Constant(1));
                projections.Add(projection.Update(one));
                ColumnExpression marker = new ColumnExpression(projection.Alias, alias, one.Type, one.TypeMapping, true);
                lifted.Add(projection.Alias, optional
                    ? sql.Case([new CaseWhenClause(sql.IsNotNull(marker), column)], null)
                    : column);
            }
            else if (IsLocal(projection.Expression, locals)
                || grouped && OpenEdgeAggregateScope.IsLocal(projection.Expression, child, allowAggregates: true))
            {
                projections.Add(projection);
            }
            else
            {
                // In particular, a scalar aggregate produces a row on empty input.
                return select;
            }
        }

        IReadOnlyList<TableExpressionBase> sources = collection.Tables;
        if (collection.Predicate is not { } predicate)
        {
            // After simplifying the predicate, a collection may no longer
            // reference its parent. OUTER APPLY still needs a null row when
            // the grouping or its input is empty. Keep the presence markers
            // for any parent values projected by the collection.
            SelectExpression childRows = collection.Update(sources, null, collection.GroupBy, null,
                projections, [], null, null);
            TableExpressionBase[] independent = [.. select.Tables];
            SqlExpression one = sql.ApplyDefaultTypeMapping(sql.Constant(1));
            independent[index] = optional
                ? new LeftJoinExpression(childRows, sql.Equal(one, one))
                : new CrossJoinExpression(childRows);
            SelectExpression joined = select.Update(independent, select.Predicate, select.GroupBy, select.Having,
                select.Projection, select.Orderings, select.Offset, select.Limit);
            return lifted.Count == 0 ? joined : new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(joined);
        }

        if (!optional && lifted.Count == 0 && IsParentFilter(predicate, parents))
        {
            // A CROSS APPLY filtered only by the parent either returns the entire
            // child set or nothing. Keep membership subqueries in WHERE, where
            // OpenEdge permits their correlations, without joining duplicate keys.
            SelectExpression independent = collection.Update(sources, null, collection.GroupBy, null,
                projections, [], null, null);
            TableExpressionBase[] cross = [.. select.Tables];
            cross[index] = new CrossJoinExpression(independent);
            SqlExpression condition = select.Predicate == null ? predicate : sql.AndAlso(select.Predicate, predicate);
            return select.Update(cross, condition, select.GroupBy, select.Having, select.Projection,
                select.Orderings, select.Offset, select.Limit);
        }

        if (predicate is ExistsExpression exists)
        {
            if (exists.Subquery is not
                {
                    Tables: [TableExpression { Table: ITable { PrimaryKey: { } key } } lookup],
                    Predicate: { } condition, Projection.Count: 0, GroupBy.Count: 0, Having: null, Limit: null, Offset: null
                } || parents.Contains(lookup.Alias) || !locals.Add(lookup.Alias)
                || !key.Columns.All(part => BindsKey(condition, lookup.Alias, part.Name, parents)))
            {
                return select;
            }

            // If the parent fixes the lookup's complete primary key, EXISTS can
            // match at most once. Joining cannot multiply the collection rows.
            sources = [.. sources, new CrossJoinExpression(lookup)];
            predicate = condition;
        }

        List<SqlExpression> groups = [.. collection.GroupBy];
        SqlExpression? filter = null;
        SqlExpression? on = null;
        (IReadOnlyList<TableExpressionBase> tablesWithLookups, IEnumerable<SqlExpression> terms) =
            ExpandKeyLookups(predicate, sources, locals, parents, sql);
        foreach (SqlExpression term in terms)
        {
            if (IsLocal(term, locals))
            {
                filter = filter == null ? term : sql.AndAlso(filter, term);
                continue;
            }

            // Neither GROUP BY nor DISTINCT may be split by a range predicate.
            // Each additional projected key must be constant for this parent.
            if ((grouped || collection.IsDistinct) && !IsLocal(term, parents))
            {
                if (PartitionKey(term, locals, parents, sql) is not { } partition)
                {
                    return select;
                }

                if (grouped && !groups.Contains(partition))
                {
                    groups.Add(partition);
                }
            }

            on = on == null ? term : sql.AndAlso(on, term);
        }

        if (on == null || !IsLocal(on, new HashSet<string>([.. locals, .. parents], StringComparer.OrdinalIgnoreCase),
                joinPredicate: !grouped))
        {
            return select;
        }

        // An explicit presence guard rules out the both-null alternative. Keeping
        // that branch makes OpenEdge match null foreign keys through optional joins.
        if (on is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso, Left: SqlUnaryExpression
            { OperatorType: ExpressionType.NotEqual } guard } conjunction
            && Equality(conjunction.Right, sql) is { } comparison
            && (guard.Operand.Equals(comparison.Left) || guard.Operand.Equals(comparison.Right)))
        {
            on = comparison;
        }

        OpenEdgeApplyJoinColumns columns = new OpenEdgeApplyJoinColumns(alias, locals, projections);
        SqlExpression match = (SqlExpression)columns.Visit(on);
        SelectExpression derived = collection.Update(tablesWithLookups, filter, groups, null, projections, [], null, null);
        TableExpressionBase[] tables = [.. select.Tables];
        tables[index] = optional ? new LeftJoinExpression(derived, match) : new InnerJoinExpression(derived, match);
        IReadOnlyList<OrderingExpression> orderings = CompleteViewOrdering(select, derived, match, sql);
        SelectExpression result = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
            select.Projection, orderings, select.Offset, select.Limit);
        return lifted.Count == 0 ? result : new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(result);
    }

    private static (IReadOnlyList<TableExpressionBase>, IEnumerable<SqlExpression>) ExpandKeyLookups(SqlExpression predicate,
        IReadOnlyList<TableExpressionBase> sources, HashSet<string> locals, HashSet<string> parents,
        ISqlExpressionFactory sql)
    {
        List<SqlExpression> terms = new List<SqlExpression>();
        foreach (SqlExpression term in Conjuncts(predicate))
        {
            // Positive membership in an entire primary key is a semijoin with
            // at most one match. A null key from a conditional projection or
            // a null item cannot match in either WHERE IN or an inner join.
            if (term is InExpression
                {
                    Item: ColumnExpression item,
                    Subquery:
                    {
                        Tables: [TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn key] } } lookup],
                        Projection: [{ Expression: { } projected }], Predicate: { } condition,
                        GroupBy.Count: 0, Having: null, Limit: null, Offset: null
                    }
                }
                && locals.Contains(item.TableAlias) && !parents.Contains(lookup.Alias)
                && IsKeyProjection(projected, lookup.Alias, key.Name) && locals.Add(lookup.Alias))
            {
                sources = [.. sources, new InnerJoinExpression(lookup, sql.Equal(item, projected))];
                terms.AddRange(Conjuncts(condition));
            }
            else
            {
                terms.Add(term);
            }
        }

        return (sources, terms);
    }

    private static bool IsKeyProjection(SqlExpression projection, string alias, string key)
    {
        if (projection is CaseExpression
            {
                Operand: null, ElseResult: null or SqlConstantExpression { Value: null },
                WhenClauses: [{ Test: { } guard, Result: { } column }]
            } && IsLocal(guard, [alias]))
        {
            projection = column;
        }

        return projection is ColumnExpression value && value.TableAlias == alias && value.Name == key;
    }

    private static IReadOnlyList<OrderingExpression> CompleteViewOrdering(
        SelectExpression select, SelectExpression view, SqlExpression match, ISqlExpressionFactory sql)
    {
        if (select is not { Alias: null, IsDistinct: false, GroupBy.Count: 0, Offset: null, Limit: null, Orderings.Count: > 0 }
            || view is not { GroupBy.Count: 0, Tables: [TableValuedFunctionExpression { IsBuiltIn: false, Arguments.Count: 0 }] })
        {
            return select.Orderings;
        }

        // A join can interleave rows from different invocations of the view.
        // Break ties only with projected correlation keys, after all explicit terms.
        List<OrderingExpression>? completed = null;
        foreach (SqlExpression term in Conjuncts(match))
        {
            if (Equality(term, sql) is not { Left: ColumnExpression left, Right: ColumnExpression right }
                || left.TableAlias == right.TableAlias)
            {
                continue;
            }

            ColumnExpression key = left.TableAlias == view.Alias ? left : right;
            ColumnExpression? projected = select.Projection.Select(item => item.Expression).OfType<ColumnExpression>()
                .FirstOrDefault(column => column.TableAlias == view.Alias && column.Name == key.Name);
            if (key.TableAlias != view.Alias || projected == null || (completed ?? select.Orderings).Any(order =>
                    order.Expression is ColumnExpression column
                    && (column.TableAlias == left.TableAlias && column.Name == left.Name
                        || column.TableAlias == right.TableAlias && column.Name == right.Name)))
            {
                continue;
            }

            completed ??= [.. select.Orderings];
            completed.Add(new OrderingExpression(projected, ascending: true));
        }

        return completed ?? select.Orderings;
    }

    private static SelectExpression LiftInnerJoins(SelectExpression collection, HashSet<string> locals,
        HashSet<string> parents, ISqlExpressionFactory sql)
    {
        // An inner join can equivalently filter a product. Move only the ON
        // predicates that refer to a parent, keeping optional joins intact.
        HashSet<string> scope = new HashSet<string>(locals, StringComparer.OrdinalIgnoreCase);
        TableExpressionBase[]? tables = null;
        SqlExpression? filter = collection.Predicate;
        for (int index = 1; index < collection.Tables.Count; index++)
        {
            if (collection.Tables[index] is not PredicateJoinExpressionBase { Table.Alias: { } alias } join
                || parents.Contains(alias) || !scope.Add(alias))
            {
                return collection;
            }

            if (join is InnerJoinExpression && !IsLocal(join.JoinPredicate, scope))
            {
                tables ??= [.. collection.Tables];
                tables[index] = new CrossJoinExpression(join.Table);
                filter = filter == null ? join.JoinPredicate : sql.AndAlso(filter, join.JoinPredicate);
            }
        }

        return tables == null ? collection : collection.Update(tables, filter, collection.GroupBy, null,
            collection.Projection, [], null, null);
    }

    private static bool IsParentFilter(SqlExpression expression, HashSet<string> parents)
        => expression switch
        {
            InExpression { Subquery: { } subquery } contains
                => IsLocal(contains.Item, parents) && IsClosedQuery(subquery, parents),
            ExistsExpression exists => IsClosedQuery(exists.Subquery, parents),
            SqlUnaryExpression unary => IsParentFilter(unary.Operand, parents),
            SqlBinaryExpression binary => IsParentFilter(binary.Left, parents) && IsParentFilter(binary.Right, parents),
            _ => IsLocal(expression, parents)
        };

    internal static bool IsIndependentSource(TableExpressionBase source)
        => source switch
        {
            TableExpression => true,
            // A parameterless mapped function reads a view. All correlations
            // from filtered view mappings are already in the WHERE predicate.
            TableValuedFunctionExpression { IsBuiltIn: false, Arguments.Count: 0 } => true,
            SelectExpression derived => IsClosedQuery(derived, []),
            SetOperationBase set => IsClosedQuery(set.Source1, []) && IsClosedQuery(set.Source2, []),
            _ => false
        };

    private static bool IsClosedQuery(SelectExpression query, HashSet<string> outer)
    {
        if (query is not
            {
                Tables: [{ Alias: { } alias } source], GroupBy.Count: 0, Having: null,
                Limit: null, Offset: null, Orderings.Count: 0
            } || !IsIndependentSource(source))
        {
            return false;
        }

        HashSet<string> scope = new HashSet<string>(outer, StringComparer.OrdinalIgnoreCase) { alias };
        return query.Projection.All(item => IsLocal(item.Expression, scope))
            && (query.Predicate == null || IsLocal(query.Predicate, scope));
    }

    private static bool AreJoinsLocal(SelectExpression collection, HashSet<string> locals, HashSet<string> parents)
    {
        // Shared-table dependents are often optional joins to filtered views of
        // the same table. Every view must be independent before removing APPLY.
        foreach (TableExpressionBase source in collection.Tables.Skip(1))
        {
            if (source is not (InnerJoinExpression or LeftJoinExpression or CrossJoinExpression)
                || source is not JoinExpressionBase { Table.Alias: { } alias } join
                || parents.Contains(alias) || !locals.Add(alias) || !IsIndependentSource(join.Table)
                || join is PredicateJoinExpressionBase on && !IsLocal(on.JoinPredicate, locals))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLocal(SqlExpression expression, HashSet<string> aliases, bool joinPredicate = false)
        => expression switch
        {
            ColumnExpression column => aliases.Contains(column.TableAlias),
            SqlConstantExpression or SqlParameterExpression => true,
            InExpression { Values: { } values } membership
                => IsLocal(membership.Item, aliases, joinPredicate)
                    && values.All(value => IsLocal(value, aliases, joinPredicate)),
            InExpression { ValuesParameter: not null } membership => IsLocal(membership.Item, aliases, joinPredicate),
            SqlUnaryExpression unary => IsLocal(unary.Operand, aliases, joinPredicate),
            SqlBinaryExpression binary => IsLocal(binary.Left, aliases, joinPredicate)
                && IsLocal(binary.Right, aliases, joinPredicate),
            // View filters can use a scalar UDF or a Boolean argument represented
            // by CASE. Keep both in ON and verify every input belongs to this join.
            SqlFunctionExpression { IsBuiltIn: false, Instance: null, Arguments: { } arguments } when joinPredicate
                => arguments.All(argument => IsLocal(argument, aliases, joinPredicate: true)),
            CaseExpression conditional when joinPredicate
                => (conditional.Operand == null || IsLocal(conditional.Operand, aliases, joinPredicate: true))
                && (conditional.ElseResult == null || IsLocal(conditional.ElseResult, aliases, joinPredicate: true))
                && conditional.WhenClauses.All(branch => IsLocal(branch.Test, aliases, joinPredicate: true)
                    && IsLocal(branch.Result, aliases, joinPredicate: true)),
            CaseExpression { Operand: null, ElseResult: null or SqlConstantExpression { Value: null },
                WhenClauses: [CaseWhenClause clause] } => IsLocal(clause.Test, aliases) && IsLocal(clause.Result, aliases),
            SqlFunctionExpression { IsBuiltIn: true, Name: "LENGTH" or "YEAR", Arguments: [SqlExpression value] }
                => IsLocal(value, aliases, joinPredicate),
            SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: { } values }
                => values.All(value => IsLocal(value, aliases, joinPredicate)),
            _ => false
        };

    internal static IEnumerable<SqlExpression> Conjuncts(SqlExpression expression)
        => expression is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction
            ? Conjuncts(conjunction.Left).Concat(Conjuncts(conjunction.Right))
            : [expression];

    private static bool BindsKey(SqlExpression predicate, string alias, string name, HashSet<string> parents)
        => Conjuncts(predicate).Any(term => term is SqlBinaryExpression { OperatorType: ExpressionType.Equal } equal
            && (equal.Left is ColumnExpression left && left.TableAlias == alias && left.Name == name && IsLocal(equal.Right, parents)
                || equal.Right is ColumnExpression right && right.TableAlias == alias && right.Name == name && IsLocal(equal.Left, parents)));

    internal static SqlBinaryExpression? Equality(SqlExpression term, ISqlExpressionFactory sql)
    {
        SqlExpression? compensation = null;
        if (term is SqlBinaryExpression { OperatorType: ExpressionType.OrElse } disjunction)
        {
            term = disjunction.Left;
            compensation = disjunction.Right;
        }

        if (term is not SqlBinaryExpression { OperatorType: ExpressionType.Equal } equality
            || compensation != null && !compensation.Equals(sql.AndAlso(sql.IsNull(equality.Left), sql.IsNull(equality.Right))))
        {
            return null;
        }

        return equality;
    }

    private static ColumnExpression? PartitionKey(SqlExpression term, HashSet<string> locals,
        HashSet<string> parents, ISqlExpressionFactory sql)
    {
        if (Equality(term, sql) is not { } equality)
        {
            return null;
        }

        (SqlExpression local, SqlExpression parent) = IsLocal(equality.Left, parents)
            ? (equality.Right, equality.Left)
            : (equality.Left, equality.Right);
        return local is ColumnExpression column && locals.Contains(column.TableAlias) && IsLocal(parent, parents)
            ? column
            : null;
    }
}
