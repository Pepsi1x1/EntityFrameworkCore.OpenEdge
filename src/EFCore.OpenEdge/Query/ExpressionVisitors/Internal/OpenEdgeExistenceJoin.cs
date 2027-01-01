#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Removes unused optional rows and reduces required lateral rows to existence checks.</summary>
internal sealed class OpenEdgeExistenceJoin(string alias) : ExpressionVisitor
{
    private bool _referenced;

    internal static Expression Rewrite(Expression expression, ISqlExpressionFactory sql)
        => expression switch
        {
            UpdateExpression update => update.Update(
                Reduce(update.SelectExpression, update.ColumnValueSetters, sql), update.ColumnValueSetters),
            ExistsExpression exists => exists.Update(Reduce(exists.Subquery, [], sql)),
            _ => expression
        };

    internal static SelectExpression Reduce(
        SelectExpression query, IReadOnlyList<ColumnValueSetter> setters, ISqlExpressionFactory sql)
    {
        if (query.Tables.Count < 2 || query.IsDistinct || query.GroupBy.Count > 0 || query.Having != null
            || query.Offset != null || query.Limit != null || query.Orderings.Count > 0
            || query.Projection.Any(item => item.Expression is not ColumnExpression)
            || query.Tables[^1] is not JoinExpressionBase { Table.Alias: { } source } last
            || last is not (LeftJoinExpression or OuterApplyExpression or CrossApplyExpression))
        {
            return query;
        }

        // Multiplicity is immaterial to EXISTS and target-only updates. Keep
        // the join whenever any predicate or setter can observe a joined value.
        OpenEdgeExistenceJoin references = new OpenEdgeExistenceJoin(source);
        references.Visit(query.Predicate);
        foreach (ProjectionExpression projection in query.Projection)
        {
            references.Visit(projection.Expression);
        }

        foreach (ColumnValueSetter setter in setters)
        {
            references.Visit(setter.Column);
            references.Visit(setter.Value);
        }

        if (references._referenced)
        {
            return query;
        }

        SqlExpression? predicate = query.Predicate;
        List<TableExpressionBase> tables = query.Tables.SkipLast(1).ToList();
        if (last is CrossApplyExpression)
        {
            if (last.Table is not SelectExpression
                {
                    Tables: [TableExpression child], GroupBy.Count: 0, Having: null,
                    Projection: [] or [{ Expression: SqlConstantExpression }],
                    Offset: null or SqlConstantExpression { Value: 0 },
                    Limit: null or SqlConstantExpression { Value: int and > 0 }
                } page || tables.Any(table => string.Equals(
                    table is JoinExpressionBase join ? join.Table.Alias : table.Alias,
                    child.Alias, StringComparison.OrdinalIgnoreCase)))
            {
                return query;
            }

            // A positive Take without Skip preserves existence. Keep the
            // correlation at the same level as the target key comparison so
            // OpenEdge need not decorrelate a second, nested EXISTS.
            tables.Add(new CrossJoinExpression(child));
            if (page.Predicate != null)
            {
                predicate = predicate == null ? page.Predicate : sql.AndAlso(predicate, page.Predicate);
            }
        }

        return query.Update(tables, predicate, [], null, query.Projection, [], null, null);
    }

    protected override Expression VisitExtension(Expression node)
    {
        if (node is ColumnExpression column && string.Equals(column.TableAlias, alias, StringComparison.OrdinalIgnoreCase))
        {
            this._referenced = true;
        }

        return this._referenced ? node : base.VisitExtension(node);
    }
}
