#nullable enable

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
        if (membership.Subquery is not { } query || !SimpleSource(query)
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
        if (!SimpleSource(query) || query.Predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.OrElse,
                Left: SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right } equal,
                Right: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.AndAlso,
                    Left: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression first },
                    Right: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression second }
                }
            }
            || !(left.Equals(first) && right.Equals(second) || left.Equals(second) && right.Equals(first)))
        {
            return exists;
        }

        string? alias = query.Tables[0].Alias;
        (ColumnExpression local, ColumnExpression outer) = left.TableAlias == alias ? (left, right) : (right, left);
        if (local.TableAlias != alias || outer.TableAlias == alias)
        {
            return exists;
        }

        // A correlated null check inside EXISTS loses the outer null rows. Test the
        // outer column here and let the independent subquery look for an inner null.
        SelectExpression match = query.Update(query.Tables, equal, [], null, [], [], null, null);
        SelectExpression missing = query.Update(query.Tables, sql.IsNull(local), [], null, [], [], null, null);
        return sql.OrElse(sql.Exists(match), sql.AndAlso(sql.IsNull(outer), sql.Exists(missing)));
    }

    private static bool SimpleSource(SelectExpression query)
        => query.Tables is [TableExpression] && query.GroupBy.Count == 0 && query.Having == null
            && query.Orderings.Count == 0 && query.Limit == null && query.Offset == null && !query.IsDistinct;
}
