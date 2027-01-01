#nullable enable

using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Counts sets over a correlated array without referencing its owner through a derived table.</summary>
internal static class OpenEdgePrimitiveSetCount
{
    internal static SqlExpression? Translate(SqlBinaryExpression comparison, ISqlExpressionFactory sql,
        ExpressionVisitor visitor)
    {
        if (comparison.OperatorType is not (ExpressionType.Equal or ExpressionType.NotEqual or ExpressionType.LessThan
            or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual))
        {
            return null;
        }

        bool reversed = comparison.Right is ScalarSubqueryExpression;
        if ((reversed ? comparison.Left : comparison.Right) is not SqlConstantExpression
                { Value: int and >= 0, TypeMapping.Converter: null } bound
            || (reversed ? comparison.Right : comparison.Left) is not ScalarSubqueryExpression
                { Subquery: { Tables: [UnionExpression { IsDistinct: true }], Predicate: null } } count
            || Translate(count, sql, visitor, (int)bound.Value) is not { } reduced)
        {
            return null;
        }

        return reversed ? comparison.Update(bound, reduced) : comparison.Update(reduced, bound);
    }

    internal static SqlExpression? Translate(ScalarSubqueryExpression aggregate, ISqlExpressionFactory sql,
        ExpressionVisitor visitor, int? threshold = null)
    {
        SelectExpression query = aggregate.Subquery;
        if (!IsSimple(query) || query.Projection is not [{ Expression: SqlFunctionExpression
                { Name: "COUNT", IsBuiltIn: true, Arguments: [SqlFragmentExpression { Sql: "*" }] } }])
        {
            return null;
        }

        if (query.Tables.Count == 2)
        {
            return CountMatches(aggregate, sql);
        }

        if (query.Tables is not [SetOperationBase operation] || !IsSimple(operation.Source1) || !IsSimple(operation.Source2))
        {
            return null;
        }

        SelectExpression left = operation.IsDistinct ? OpenEdgePrimitiveSetPage.Unwrap(operation.Source1, threshold) : operation.Source1;
        SelectExpression right = operation.IsDistinct ? OpenEdgePrimitiveSetPage.Unwrap(operation.Source2, threshold) : operation.Source2;
        bool arrayFirst = left.Tables is [FromSqlExpression];
        SelectExpression array = arrayFirst ? left : right;
        SelectExpression independent = arrayFirst ? right : left;
        if (array is not { Tables: [FromSqlExpression positions], Predicate: { } predicate }
            || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string name
            || independent is not { Tables: [ValuesExpression { RowValues: { Count: > 0 } } values], Predicate: null })
        {
            return null;
        }

        if (!operation.IsDistinct)
        {
            // Concat retains duplicates and nulls on both sides. EF may have
            // removed the projections entirely because only row counts matter.
            return operation is UnionExpression && query.Predicate == null
                ? sql.Add(CountRows(query, array, predicate), CountRows(query, independent, null), aggregate.TypeMapping)
                : null;
        }

        // SQL IN and COUNT(DISTINCT) do not model null as a set element.
        // Only accept independent non-null integers and their standard mapping.
        if (array.Projection is not [{ Expression: JsonScalarExpression
            {
                IsNullable: false, Json: ColumnExpression document, Path: [{ ArrayIndex: ColumnExpression ordinal }]
            } item }] || ordinal.Name != name || ordinal.TableAlias != positions.Alias || item.Type != typeof(int)
            || !IsElementFilter(predicate, ordinal, item)
            || independent.Projection is not [{ Expression: ColumnExpression key }]
            || key.TableAlias != values.Alias || key.Type != typeof(int) || key.TypeMapping?.Converter != null
            || ReadValues(values, key, visitor) is not { } items)
        {
            return null;
        }

        bool ordered = array.Orderings is [{ Expression: JsonScalarExpression }];
        if (OpenEdgePrimitiveCollection.DistinctPosition(document, ordinal, sql, array.Offset as SqlConstantExpression,
            last: ordered) is not { } uniquePosition)
        {
            return null;
        }

        if (ordered)
        {
            // The last copy has the greatest stable rank among equal values.
            // Exactly that copy survives if any copy is left after the skip.
            if (visitor.Visit(array) is not SelectExpression { Predicate: { } range } page
                || OpenEdgePrimitiveArrayRank.Translate(page, range, positions.Alias, name, sql) is not { } ranked)
            {
                return null;
            }

            predicate = ranked;
        }
        else
        {
            predicate = OpenEdgePrimitiveSetPage.Restrict(array, ordinal, predicate, sql);
        }

        SqlExpression? valuesFilter = null;
        if (query.Predicate != null)
        {
            if (!CanRepeat(query.Predicate, operation.Alias))
            {
                return null;
            }

            string column = operation.Source1.Projection[0].Alias;
            SqlExpression filter = Rebind(query.Predicate, operation.Alias, column, item);
            predicate = sql.AndAlso(predicate, filter);
            valuesFilter = Rebind(query.Predicate, operation.Alias, column, key);
        }

        // Partition the union into all independent values and just the array
        // values missing from that set. Intersections count the overlap alone.
        SqlExpression membership = sql.In(item, items);
        bool onlyArray = operation is UnionExpression || operation is ExceptExpression && arrayFirst;
        SqlExpression match = onlyArray ? sql.Not(membership) : membership;
        predicate = sql.AndAlso(sql.AndAlso(predicate, uniquePosition), match);
        SqlExpression arrayCount = CountRows(query, array, predicate);
        if (operation is IntersectExpression || operation is ExceptExpression && arrayFirst)
        {
            return arrayCount;
        }

        // OpenEdge rejects COUNT(DISTINCT (expression)). Group the independent
        // input on the value first, without introducing another array scan.
        SelectExpression unique = independent.Update(independent.Tables, valuesFilter, [key], null,
            independent.Projection, [], null, null).WithAlias(operation.Alias);
        SelectExpression contents = query.Update([unique], null, [], null, query.Projection, [], null, null);
        SqlExpression valuesCount = new ScalarSubqueryExpression(contents);
        return operation switch
        {
            UnionExpression => sql.Add(valuesCount, arrayCount, aggregate.TypeMapping),
            ExceptExpression => sql.Subtract(valuesCount, arrayCount, aggregate.TypeMapping),
            _ => null
        };
    }

    private static SqlExpression? CountMatches(ScalarSubqueryExpression aggregate, ISqlExpressionFactory sql)
    {
        // OpenEdge disallows the owner in a nested join's ON or a derived
        // projection. Inner join conditions can safely move into WHERE.
        SelectExpression query = aggregate.Subquery;
        TableExpressionBase[] sources;
        SqlExpression predicate;
        if (query.Tables is [FromSqlExpression positions, InnerJoinExpression { Table: ValuesExpression values } join]
            && positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION) != null && query.Predicate != null)
        {
            sources = [positions, new CrossJoinExpression(values)];
            predicate = sql.AndAlso(query.Predicate, join.JoinPredicate);
        }
        else if (query.Tables is [ValuesExpression items, InnerJoinExpression
            {
                Table: SelectExpression
                {
                    Alias: { } alias, Tables: [FromSqlExpression ordinals], Predicate: { } filter,
                    Projection: [{ Expression: JsonScalarExpression item, Alias: { } name }]
                } array
            } nested] && query.Predicate == null && IsSimple(array) && ordinals.Alias != items.Alias
            && ordinals.FindAnnotation(OpenEdgeJsonOrdinals.POSITION) != null)
        {
            sources = [items, new CrossJoinExpression(ordinals)];
            predicate = sql.AndAlso(filter, Rebind(nested.JoinPredicate, alias, name, item));
        }
        else
        {
            return null;
        }

        return aggregate.Update(query.Update(sources, predicate, [], null, query.Projection, [], null, null));
    }

    private static bool IsSimple(SelectExpression query)
        => query is { Offset: null, Limit: null, GroupBy.Count: 0, Having: null, IsDistinct: false, Orderings.Count: 0 };

    private static SqlExpression CountRows(SelectExpression aggregate, SelectExpression source, SqlExpression? predicate)
        => new ScalarSubqueryExpression(aggregate.Update(source.Tables, predicate, [], null, aggregate.Projection, [], null, null));

    private static bool IsElementFilter(SqlExpression predicate, ColumnExpression ordinal, JsonScalarExpression item)
    {
        // Filtering before deduplication is equivalent only when all occurrences
        // of the same value are treated alike.
        if (predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } both)
        {
            return IsElementFilter(both.Left, ordinal, item) && CanRepeat(both.Right, null, item);
        }

        return predicate is SqlBinaryExpression { OperatorType: ExpressionType.LessThan } bound && ordinal.Equals(bound.Left);
    }

    private static bool CanRepeat(SqlExpression expression, string? alias, JsonScalarExpression? item = null)
        => expression switch
        {
            SqlConstantExpression or SqlParameterExpression => true,
            ColumnExpression column => column.TableAlias == alias,
            JsonScalarExpression scalar => scalar.Equals(item),
            SqlUnaryExpression unary => CanRepeat(unary.Operand, alias, item),
            SqlBinaryExpression binary => CanRepeat(binary.Left, alias, item) && CanRepeat(binary.Right, alias, item),
            _ => false
        };

    private static SqlExpression Rebind(SqlExpression expression, string alias, string name, SqlExpression value)
    {
        Dictionary<string, SqlExpression> replacements = new Dictionary<string, SqlExpression> { [name] = value };
        return (SqlExpression)new OpenEdgeApplyLiftedColumns(alias, replacements).Visit(expression);
    }

    private static SqlExpression[]? ReadValues(ValuesExpression source, ColumnExpression key, ExpressionVisitor visitor)
    {
        // Bind collection elements as projections before moving them into IN.
        // OpenEdge cannot type placeholders against a correlated Java expression
        // and does not support an IN subquery there.
        int index = source.ColumnNames.Count - 1;
        if (index < 0 || source.ColumnNames[index] != key.Name
            || visitor.Visit(source) is not ValuesExpression { RowValues: { } rows })
        {
            return null;
        }

        SqlExpression[] items = new SqlExpression[rows.Count];
        for (int row = 0; row < rows.Count; row++)
        {
            SqlExpression value = rows[row].Values[index];
            if (value is SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: { } argument }
                && value.Type == typeof(int))
            {
                value = argument;
            }

            if (value.Type != typeof(int) || value.TypeMapping?.Converter != null
                || value is not SqlConstantExpression { Value: int })
            {
                return null;
            }

            items[row] = value;
        }

        return items;
    }
}
