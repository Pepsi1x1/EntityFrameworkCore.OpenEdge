#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Removes scalar lookups from a grouping key when the join cannot multiply input rows.</summary>
internal static class OpenEdgeGroupedLookup
{
    internal static SelectExpression Rewrite(SelectExpression select)
    {
        if (select is not
            {
                GroupBy: [ColumnExpression key],
                Tables: [SelectExpression
                {
                    Alias: { } alias, Tables: [TableExpressionBase source], Predicate: null,
                    Having: null, IsDistinct: false, Limit: null, Offset: null, Orderings.Count: 0,
                    Projection: [ProjectionExpression { Expression: ScalarSubqueryExpression scalar } projection]
                } lookup]
            } || alias != key.TableAlias || projection.Alias != key.Name
            || scalar.Subquery is not
            {
                Tables: [TableExpression candidate], Projection: [{ Expression: ColumnExpression field }],
                Predicate: { } predicate, GroupBy.Count: 0, Having: null, IsDistinct: false,
                Offset: null, Limit: SqlConstantExpression { Value: 1 }
            } child || candidate.Alias == source.Alias || field.TableAlias != candidate.Alias
            || child.Orderings.Any(order => order.Expression is not ColumnExpression column || column.TableAlias != candidate.Alias))
        {
            return select;
        }

        SelectExpression rewritten;
        if (lookup.GroupBy.Count == 0 && source is TableExpression table
            && candidate.Table is ITable { PrimaryKey.Columns: [IColumn primary] }
            && predicate is SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
            } && (IsKeyPair(left, right, candidate, table, primary) || IsKeyPair(right, left, candidate, table, primary)))
        {
            // Equality on the complete primary key returns at most one match.
            // A missing principal contributes a NULL key, just like an empty scalar.
            LeftJoinExpression join = new LeftJoinExpression(candidate, predicate);
            rewritten = lookup.Update([table, join], null, [], null,
                [projection.Update(field.MakeNullable())], [], null, null);
        }
        else
        {
            bool direct = lookup.GroupBy.Count != 0;
            SelectExpression? grouped = direct ? lookup : source as SelectExpression;
            if (grouped == null || ProjectedKey(grouped, direct, candidate, field, predicate) is not { } part)
            {
                return select;
            }

            rewritten = lookup.Update(lookup.Tables, null, lookup.GroupBy, null, [projection.Update(part)], [], null, null);
        }

        return select.Update([rewritten], select.Predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
    }

    private static bool IsKeyPair(ColumnExpression inner, ColumnExpression outer, TableExpression candidate,
        TableExpression table, IColumn primary)
        => inner.TableAlias == candidate.Alias && inner.Name == primary.Name && outer.TableAlias == table.Alias;

    private static ColumnExpression? ProjectedKey(SelectExpression grouped, bool direct, TableExpression candidate,
        ColumnExpression field, SqlExpression predicate)
    {
        if (grouped is not { Tables: [TableExpression original], Alias: { } groupAlias }
            || !ReferenceEquals(original.Table, candidate.Table) || grouped.GroupBy.Count == 0
            || !direct && grouped.Projection.Count != grouped.GroupBy.Count)
        {
            return null;
        }

        // The source group proves the lookup has a witness. Its key components
        // are identical on every row, independent of the order of the lookup.
        string alias = direct ? original.Alias : groupAlias;
        Dictionary<string, ColumnExpression> columns = [];
        for (int index = 0; index < grouped.GroupBy.Count; index++)
        {
            SqlExpression value = direct ? grouped.GroupBy[index] : grouped.Projection[index].Expression;
            if (value is not ColumnExpression column || column.TableAlias != original.Alias
                || !grouped.GroupBy.Contains(column)
                || !columns.TryAdd(direct ? column.Name : grouped.Projection[index].Alias, column))
            {
                return null;
            }
        }

        ColumnExpression? result = null;
        return Match(predicate) && columns.Count == 0 ? result : null;

        bool Match(SqlExpression term)
        {
            if (term is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } conjunction)
            {
                return Match(conjunction.Left) && Match(conjunction.Right);
            }

            SqlExpression equality = term is SqlBinaryExpression { OperatorType: ExpressionType.OrElse } either
                ? either.Left : term;
            if (equality is not SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression first, Right: ColumnExpression second
                })
            {
                return false;
            }

            ColumnExpression parent = first.TableAlias == alias ? first : second;
            if (parent.TableAlias != alias || !columns.Remove(parent.Name, out ColumnExpression? source)
                || OpenEdgeGroupedKey.MatchKey(term, parent) is not { } child
                || child.TableAlias != candidate.Alias || child.Name != source.Name || child.Type != source.Type
                || source.IsNullable && ReferenceEquals(equality, term))
            {
                return false;
            }

            if (child.Name == field.Name && child.Type == field.Type)
            {
                result = parent;
            }

            return true;
        }
    }
}
