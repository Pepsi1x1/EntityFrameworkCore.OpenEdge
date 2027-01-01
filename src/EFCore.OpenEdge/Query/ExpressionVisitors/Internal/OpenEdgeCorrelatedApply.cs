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

            if (source is OuterApplyExpression or CrossApplyExpression && table is SelectExpression
                {
                    Tables: [TableExpression child, ..], Predicate: { } predicate,
                    IsDistinct: false, Limit: null, Offset: null, Having: null, Orderings.Count: 0
                } collection && !parents.Contains(child.Alias))
            {
                select = RewriteCollection(select, index, collection, child, predicate, parents, sql);
            }

            parents.Add(table.Alias);
        }

        return select;
    }

    private static SelectExpression RewriteCollection(SelectExpression select, int index, SelectExpression collection,
        TableExpression child, SqlExpression predicate, HashSet<string> parents, ISqlExpressionFactory sql)
    {
        if (collection.Alias is not string alias)
        {
            return select;
        }

        bool grouped = collection.GroupBy.Count > 0;
        bool optional = select.Tables[index] is OuterApplyExpression;
        List<ProjectionExpression> projections = new List<ProjectionExpression>();
        Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> locals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { child.Alias };

        if (!AreJoinsLocal(collection, locals, parents) || collection.GroupBy.Any(key => !IsLocal(key, locals)))
        {
            return select;
        }

        foreach (ProjectionExpression projection in collection.Projection)
        {
            if (projection.Expression is ColumnExpression column && parents.Contains(column.TableAlias))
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
                || grouped && OpenEdgeAggregateScope.IsLocal(projection.Expression, child.Alias, allowAggregates: true))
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
        foreach (SqlExpression term in Conjuncts(predicate))
        {
            if (IsLocal(term, locals))
            {
                filter = filter == null ? term : sql.AndAlso(filter, term);
                continue;
            }

            // A group must never be split by a non-equality correlation. Each
            // additional grouping key must be constant for this parent.
            if (grouped && !IsLocal(term, parents))
            {
                if (PartitionKey(term, locals, parents, sql) is not { } partition)
                {
                    return select;
                }

                if (!groups.Contains(partition))
                {
                    groups.Add(partition);
                }
            }

            on = on == null ? term : sql.AndAlso(on, term);
        }

        if (on == null || !IsLocal(on, new HashSet<string>([.. locals, .. parents], StringComparer.OrdinalIgnoreCase)))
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
        SelectExpression derived = collection.Update(sources, filter, groups, null, projections, [], null, null);
        TableExpressionBase[] tables = [.. select.Tables];
        tables[index] = optional ? new LeftJoinExpression(derived, match) : new InnerJoinExpression(derived, match);
        SelectExpression result = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
        return lifted.Count == 0 ? result : new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(result);
    }

    private static bool AreJoinsLocal(SelectExpression collection, HashSet<string> locals, HashSet<string> parents)
    {
        // Shared-table dependents are often optional joins to filtered views of
        // the same table. Every view must be independent before removing APPLY.
        foreach (TableExpressionBase source in collection.Tables.Skip(1))
        {
            if (source is not (InnerJoinExpression or LeftJoinExpression)
                || source is not PredicateJoinExpressionBase { Table.Alias: { } alias } join
                || parents.Contains(alias) || !locals.Add(alias) || !IsLocal(join.JoinPredicate, locals))
            {
                return false;
            }

            if (join.Table is TableExpression)
            {
                continue;
            }

            if (join.Table is not SelectExpression
                {
                    Tables: [TableExpression table], GroupBy.Count: 0, Having: null,
                    Limit: null, Offset: null, Orderings.Count: 0
                } derived)
            {
                return false;
            }

            HashSet<string> scope = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { table.Alias };
            if (derived.Projection.Any(item => !IsLocal(item.Expression, scope))
                || derived.Predicate != null && !IsLocal(derived.Predicate, scope))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLocal(SqlExpression expression, HashSet<string> aliases)
        => expression switch
        {
            ColumnExpression column => aliases.Contains(column.TableAlias),
            SqlConstantExpression or SqlParameterExpression => true,
            SqlUnaryExpression unary => IsLocal(unary.Operand, aliases),
            SqlBinaryExpression binary => IsLocal(binary.Left, aliases) && IsLocal(binary.Right, aliases),
            CaseExpression { Operand: null, ElseResult: null or SqlConstantExpression { Value: null },
                WhenClauses: [CaseWhenClause clause] } => IsLocal(clause.Test, aliases) && IsLocal(clause.Result, aliases),
            SqlFunctionExpression { IsBuiltIn: true, Name: "LENGTH", Arguments: [SqlExpression value] }
                => IsLocal(value, aliases),
            _ => false
        };

    private static IEnumerable<SqlExpression> Conjuncts(SqlExpression expression)
        => expression is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction
            ? Conjuncts(conjunction.Left).Concat(Conjuncts(conjunction.Right))
            : [expression];

    private static bool BindsKey(SqlExpression predicate, string alias, string name, HashSet<string> parents)
        => Conjuncts(predicate).Any(term => term is SqlBinaryExpression { OperatorType: ExpressionType.Equal } equal
            && (equal.Left is ColumnExpression left && left.TableAlias == alias && left.Name == name && IsLocal(equal.Right, parents)
                || equal.Right is ColumnExpression right && right.TableAlias == alias && right.Name == name && IsLocal(equal.Left, parents)));

    private static SqlBinaryExpression? Equality(SqlExpression term, ISqlExpressionFactory sql)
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
