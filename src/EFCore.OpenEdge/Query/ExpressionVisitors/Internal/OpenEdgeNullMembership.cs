#nullable enable

using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Keeps null membership explicit when OpenEdge decorrelates EXISTS to an equality join.</summary>
internal static class OpenEdgeNullMembership
{
    internal static SqlExpression? Match(InExpression membership, ISqlExpressionFactory sql)
    {
        SqlExpression item = membership.Item;
        if (membership.Subquery is not { Tables: [TableExpression] } query || !IsUnpaged(query)
            || query.Projection is not [{ Expression: ColumnExpression column }]
            || column.TableAlias != query.Tables[0].Alias
            || item is not (ColumnExpression or SqlConstantExpression { Value: not null } or SqlParameterExpression)
            || item is ColumnExpression outer && outer.TableAlias == column.TableAlias)
        {
            return null;
        }

        // COALESCE(item IN (SELECT value ...), false) is true only for an equal row.
        // SQL equality inside EXISTS discards the UNKNOWN rows without a second scan.
        SqlExpression predicate = sql.Equal(column, item);
        if (query.Predicate != null)
        {
            predicate = sql.AndAlso(query.Predicate, predicate);
        }

        return sql.Exists(query.Update(query.Tables, predicate, [], null, [], [], null, null));
    }

    internal static SqlExpression Rewrite(ExistsExpression exists, ISqlExpressionFactory sql)
    {
        SelectExpression query = exists.Subquery;
        if (!IsUnpaged(query) || query.Predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.OrElse,
                Left: SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: { } left, Right: { } right } equal,
                Right: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.AndAlso,
                    Left: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: { } first },
                    Right: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: { } second }
                }
            }
            || !(left.Equals(first) && right.Equals(second) || left.Equals(second) && right.Equals(first)))
        {
            return exists;
        }

        if (query.Tables is not ([TableExpression] or [TableExpression, LeftJoinExpression { Table: TableExpression or SelectExpression }])
            || SourceAlias(left) is not { } leftAlias || SourceAlias(right) is not { } rightAlias)
        {
            return exists;
        }

        bool Local(string alias)
            => alias == query.Tables[0].Alias
                || query.Tables is [_, LeftJoinExpression join] && alias == join.Table.Alias;

        bool leftIsLocal = Local(leftAlias);
        if (leftIsLocal == Local(rightAlias))
        {
            return exists;
        }

        (SqlExpression local, SqlExpression outer) = leftIsLocal ? (left, right) : (right, left);
        // A correlated null check inside EXISTS loses the outer null rows. Test the
        // outer column here and let the independent subquery look for an inner null.
        SelectExpression match = query.Update(query.Tables, equal, [], null, [], [], null, null);
        SelectExpression missing = query.Update(query.Tables, sql.IsNull(local), [], null, [], [], null, null);
        return sql.OrElse(sql.Exists(match), sql.AndAlso(sql.IsNull(outer), sql.Exists(missing)));
    }

    internal static InExpression UnwrapDistinct(InExpression membership)
    {
        if (membership.Subquery is not
            {
                Tables: [SelectExpression
                {
                    Alias: { } alias, Tables: [TableExpression table], IsDistinct: true, Predicate: not null,
                    Limit: null, Offset: null, GroupBy.Count: 0, Having: null, Orderings.Count: 0
                } distinct],
                Predicate: null, Projection: [ProjectionExpression projection]
            } query || !IsUnpaged(query) || SourceAlias(projection.Expression) != alias)
        {
            return membership;
        }

        // IN ignores multiplicity, including duplicate nulls. Removing the
        // derived DISTINCT lets a correlated predicate see its parent alias.
        Dictionary<string, SqlExpression> fields = [];
        foreach (ProjectionExpression item in distinct.Projection)
        {
            if (item.Expression is not ColumnExpression value || value.TableAlias != table.Alias
                || !fields.TryAdd(item.Alias, value))
            {
                return membership;
            }
        }

        OpenEdgeApplyLiftedColumns visitor = new OpenEdgeApplyLiftedColumns(alias, fields);
        SqlExpression lifted = (SqlExpression)visitor.Visit(projection.Expression);
        if (SourceAlias(lifted) != table.Alias)
        {
            return membership;
        }

        SelectExpression source = query.Update(distinct.Tables, distinct.Predicate, [], null,
            [projection.Update(lifted)], [], null, null);
        return membership.Update(membership.Item, source);
    }

    // Optional entities sharing a table use a CASE on their own required
    // columns. Keep the entire presence test together with its value.
    private static string? SourceAlias(SqlExpression value)
        => value switch
        {
            ColumnExpression column => column.TableAlias,
            CaseExpression
            {
                Operand: null, ElseResult: null,
                WhenClauses: [{ Test: { } test, Result: ColumnExpression result }]
            } when OpenEdgeAggregateScope.IsLocal(test, result.TableAlias) => result.TableAlias,
            _ => null
        };

    private static bool IsUnpaged(SelectExpression query)
        => query.GroupBy.Count == 0 && query.Having == null
            && query.Orderings.Count == 0 && query.Limit == null && query.Offset == null && !query.IsDistinct;
}
