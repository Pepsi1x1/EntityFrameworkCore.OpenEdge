#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Evaluates group keys and aggregates before correlated scalar projections use them.</summary>
internal sealed class OpenEdgeGroupedProjection(string source, IReadOnlyList<SqlExpression> keys) : ExpressionVisitor
{
    private const string GROUP_ALIAS = "oe_group";
    private readonly List<ProjectionExpression> _values = [];
    private string? _child;
    private bool _correlated;
    private bool _valid = true;

    internal static SelectExpression Rewrite(SelectExpression select)
    {
        if (select is not
            {
                Tables: [TableExpression or SelectExpression], GroupBy.Count: > 0, Having: null,
                Orderings.Count: 0, IsDistinct: false, Limit: null, Offset: null
            }
            || select.Tables[0].Alias is not { } alias
            || select.GroupBy.Any(key => key is not ColumnExpression column || column.TableAlias != alias)
            || select.Predicate != null && !OpenEdgeAggregateScope.IsLocal(select.Predicate, alias))
        {
            return select;
        }

        OpenEdgeGroupedProjection visitor = new OpenEdgeGroupedProjection(alias, select.GroupBy);
        ProjectionExpression[] projections = new ProjectionExpression[select.Projection.Count];
        for (int i = 0; i < projections.Length; i++)
        {
            projections[i] = visitor.VisitAndConvert(select.Projection[i], nameof(Rewrite));
        }

        if (!visitor._valid || !visitor._correlated)
        {
            return select;
        }

        // OpenEdge can collapse a grouped query when a correlated scalar reads
        // a computed key, and rejects outer aggregates in the scalar's WHERE.
        SelectExpression groups = select.Update(select.Tables, select.Predicate, select.GroupBy, null, visitor._values, [], null, null);
        return select.Update([groups.WithAlias(GROUP_ALIAS)], null, [], null, projections, [], null, null);
    }

    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case ScalarSubqueryExpression scalar when this._child == null:
                return this.RewriteScalar(scalar);
            case ColumnExpression column when column.TableAlias == this._child:
                return column;
            case ColumnExpression key when keys.Contains(key):
                return this.Reference(key, key.IsNullable);
            case SqlFunctionExpression { IsBuiltIn: true, Name: "MIN" or "MAX" or "SUM" or "AVG" or "COUNT" } aggregate:
                if (aggregate.Arguments is [SqlExpression input] && OpenEdgeAggregateScope.IsLocal(input, source)
                    && (this._child == null || input is ColumnExpression))
                {
                    return this.Reference(aggregate, aggregate.IsNullable);
                }

                this._valid = false;
                return aggregate;
            case SelectExpression or ColumnExpression:
                this._valid = false;
                return node;
            default:
                return base.VisitExtension(node);
        }
    }

    private SqlExpression RewriteScalar(ScalarSubqueryExpression scalar)
    {
        SelectExpression child = scalar.Subquery;
        if (child is
            {
                Tables: [TableExpression table], Predicate: { } filter, Projection: [ProjectionExpression projection],
                IsDistinct: false, Having: null, Offset: null
            }
            && !string.Equals(table.Alias, source, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(table.Alias, GROUP_ALIAS, StringComparison.OrdinalIgnoreCase))
        {
            if (child.GroupBy.Count == 0 && child.Limit == null && child.Orderings.Count == 0
                && OpenEdgeAggregateScope.IsLocal(projection.Expression, table.Alias, allowAggregates: true))
            {
                this._child = table.Alias;
                SqlExpression predicate = (SqlExpression)this.Visit(filter);
                this._child = null;
                return scalar.Update(child.Update(child.Tables, predicate, [], null, child.Projection, [], null, null));
            }

            if (child.GroupBy is [ColumnExpression key] && key.TableAlias == table.Alias
                && child.Limit is SqlConstantExpression { Value: 1 }
                && filter is SqlBinaryExpression { OperatorType: ExpressionType.Equal } equal
                && (key.Equals(equal.Left) && equal.Right is SqlConstantExpression or SqlParameterExpression
                    || key.Equals(equal.Right) && equal.Left is SqlConstantExpression or SqlParameterExpression)
                && projection.Expression is SqlBinaryExpression { OperatorType: ExpressionType.Add or ExpressionType.Subtract } binary)
            {
                SqlExpression? result = this.SplitArithmetic(child, projection, binary, table.Alias);
                if (result != null)
                {
                    return result;
                }
            }
        }

        this._valid = false;
        return scalar;
    }

    private SqlExpression? SplitArithmetic(SelectExpression child, ProjectionExpression projection, SqlBinaryExpression binary, string alias)
    {
        // Equality on the only group key guarantees at most one result. Keep
        // GROUP BY so an empty input still returns no row. Addition/subtraction
        // propagate that null before EF applies the FirstOrDefault fallback.
        bool first = OpenEdgeAggregateScope.IsLocal(binary.Left, alias, allowAggregates: true);
        SqlExpression local = first ? binary.Left : binary.Right;
        if ((first ? binary.Right : binary.Left) is not SqlFunctionExpression
            {
                IsBuiltIn: true, Name: "MIN" or "MAX" or "SUM" or "AVG" or "COUNT", Arguments: [ColumnExpression input]
            } aggregate || input.TableAlias != source
            || local is not SqlFunctionExpression { IsBuiltIn: true, Name: "MIN" or "MAX" or "SUM" or "AVG" or "COUNT" }
            || !OpenEdgeAggregateScope.IsLocal(local, alias, allowAggregates: true))
        {
            return null;
        }

        this._correlated = true;
        ColumnExpression outer = this.Reference(aggregate, aggregate.IsNullable);
        SelectExpression single = child.Update(child.Tables, child.Predicate, child.GroupBy, null, [projection.Update(local)], [], null, null);
        ScalarSubqueryExpression scalar = new ScalarSubqueryExpression(single);
        return first ? binary.Update(scalar, outer) : binary.Update(outer, scalar);
    }

    private ColumnExpression Reference(SqlExpression value, bool nullable)
    {
        this._correlated |= this._child != null;
        int index = this._values.FindIndex(projection => projection.Expression.Equals(value));
        if (index < 0)
        {
            index = this._values.Count;
            this._values.Add(new ProjectionExpression(value, $"oe_value{index}"));
        }

        return new ColumnExpression(this._values[index].Alias, GROUP_ALIAS, value.Type, value.TypeMapping, nullable);
    }
}
