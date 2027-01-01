#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Eliminates membership tests covered by the complete set of concrete source columns.</summary>
internal static class OpenEdgeUnionPredicate
{
    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Tables is not [SelectExpression or UnionExpression, ..]
            || select.Tables.Skip(1).Any(table => table is not CrossJoinExpression)
            || select.Predicate == null)
        {
            return select;
        }

        SqlExpression membership = select.Predicate;
        bool negated = membership is SqlUnaryExpression { OperatorType: ExpressionType.Not };
        if (negated)
        {
            membership = ((SqlUnaryExpression)membership).Operand;
        }

        // OpenEdge can lose or multiply rows when correlating two UNION ALLs.
        // A row is always a member of its own unfiltered projection. Prove
        // inclusion by physical column, following any intervening aliases.
        if (GetColumns(membership, sql) is not { } columns)
        {
            return select;
        }

        HashSet<IColumn> current = new HashSet<IColumn>();
        HashSet<IColumn> available = new HashSet<IColumn>();
        if (!Collect(select.Tables[0], columns.Item, current) || !Collect(columns.Lookup, columns.Value, available)
            || current.Count < 2 || !current.IsSubsetOf(available))
        {
            return select;
        }

        SqlExpression? predicate = negated ? sql.Equal(sql.Constant(1), sql.Constant(0)) : null;
        return select.Update(select.Tables, predicate, select.GroupBy, select.Having, select.Projection,
            select.Orderings, select.Offset, select.Limit);
    }

    private static (ColumnExpression Item, ColumnExpression Value, TableExpressionBase Lookup)? GetColumns(
        SqlExpression predicate, ISqlExpressionFactory sql)
    {
        if (predicate is InExpression
            {
                Item: ColumnExpression { IsNullable: false } outer,
                Subquery: { Tables: [TableExpressionBase source], Predicate: null,
                    Projection: [{ Expression: ColumnExpression projected }] } query
            } && IsUnbounded(query))
        {
            return (outer, projected, source);
        }

        // SQL equality alone cannot match nulls. Require EF's exact null
        // compensation when the item may be nullable.
        if (predicate is ExistsExpression
            {
                Subquery: { Tables: [TableExpressionBase table], Predicate: SqlBinaryExpression
                    { OperatorType: ExpressionType.OrElse } test } exists
            } && IsUnbounded(exists)
            && OpenEdgeCorrelatedApply.Equality(test, sql) is { Left: ColumnExpression left, Right: ColumnExpression right }
            && left.TableAlias != right.TableAlias)
        {
            return left.TableAlias == table.Alias ? (right, left, table) : (left, right, table);
        }

        return null;
    }

    private static bool IsUnbounded(SelectExpression select)
        => select.GroupBy.Count == 0 && select.Having == null && select.Limit == null && select.Offset == null;

    private static bool Collect(TableExpressionBase source, ColumnExpression value, HashSet<IColumn> result)
    {
        if (source.Alias != value.TableAlias)
        {
            return false;
        }

        switch (source)
        {
            case TableExpression { Table: ITable table } when table.FindColumn(value.Name) is { } column:
                result.Add(column);
                return true;
            case SelectExpression wrapper:
                return CollectProjection(wrapper, value.Name, result);
            case UnionExpression union:
                // Set operations align by ordinal. Only accept projections whose
                // corresponding output names agree as well.
                for (int i = 0; i < union.Source1.Projection.Count; i++)
                {
                    if (union.Source1.Projection[i].Alias == value.Name)
                    {
                        return union.Source2.Projection[i].Alias == value.Name
                            && CollectProjection(union.Source1, value.Name, result)
                            && CollectProjection(union.Source2, value.Name, result);
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private static bool CollectProjection(SelectExpression select, string name, HashSet<IColumn> result)
    {
        if (select.Tables is not [TableExpressionBase source] || select.Predicate != null || !IsUnbounded(select))
        {
            return false;
        }

        ProjectionExpression? projection = select.Projection.FirstOrDefault(item => item.Alias == name);
        return projection?.Expression is ColumnExpression column && Collect(source, column, result);
    }
}
