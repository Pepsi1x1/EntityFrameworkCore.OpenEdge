#nullable enable

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Removes a correlated arm of UNION when the other arm already contains every one of its rows.</summary>
internal static class OpenEdgeInlineUnion
{
    internal static SelectExpression? Rewrite(TableExpression parent, TableExpressionBase source)
    {
        if (source is SelectExpression { Tables: [UnionExpression inner], Alias: { } alias } wrapper
            && IsUnrestricted(wrapper) && wrapper.Projection[0].Expression is ColumnExpression value
            && value.TableAlias == inner.Alias && inner.Source1.Projection is [{ Alias: { } name }] && value.Name == name)
        {
            return Project(parent, inner, alias, wrapper.Projection[0].Alias);
        }

        return source is UnionExpression union && union.Source1.Projection is [{ Alias: { } output }]
            ? Project(parent, union, union.Alias, output)
            : null;
    }

    private static SelectExpression? Project(TableExpression parent, UnionExpression union, string alias, string output)
    {
        if (!union.IsDistinct || !IsUnrestricted(union.Source1) || !IsUnrestricted(union.Source2))
        {
            return null;
        }

        bool tableFirst = union.Source1.Tables is [TableExpression];
        SelectExpression complete = tableFirst ? union.Source1 : union.Source2;
        SelectExpression inline = tableFirst ? union.Source2 : union.Source1;
        if (complete.Tables is not [TableExpression table] || table.Table != parent.Table
            || complete.Projection[0].Expression is not ColumnExpression column
            || column.TableAlias != table.Alias || column.TypeMapping?.Converter != null
            || table.Table is not ITable owner || owner.FindColumn(column.Name) == null
            || !ProjectsParentColumn(inline, parent, column))
        {
            return null;
        }

        // Each outer row proves the independent arm is nonempty. Its projected
        // value is already in that arm, even if null, under UNION set semantics.
        ProjectionExpression projection = new ProjectionExpression(column, output);
        SelectExpression unique = complete.Update(complete.Tables, null, [], null, [projection], [], null, null)
            .WithAlias(alias);
        unique.IsDistinct = true;
        return unique;
    }

    private static bool IsUnrestricted(SelectExpression source)
        => source is
        {
            Predicate: null, GroupBy.Count: 0, Having: null, Offset: null, Limit: null,
            Orderings.Count: 0, Projection.Count: 1
        };

    private static bool ProjectsParentColumn(SelectExpression inline, TableExpression parent, ColumnExpression target)
    {
        if (inline.Projection[0].Expression is not ColumnExpression item)
        {
            return false;
        }

        if (inline.Tables.Count == 0)
        {
            return IsParentColumn(item);
        }

        if (inline.Tables is not [ValuesExpression { RowValues: { Count: > 0 } rows } source]
            || item.TableAlias != source.Alias || item.Name != source.ColumnNames[^1])
        {
            return false;
        }

        foreach (RowValueExpression row in rows)
        {
            SqlExpression value = row.Values[^1];
            if (value is SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast
                && cast.Type == target.Type && cast.TypeMapping == target.TypeMapping)
            {
                value = cast.Operand;
            }

            if (value is not ColumnExpression column || !IsParentColumn(column))
            {
                return false;
            }
        }

        return true;

        bool IsParentColumn(ColumnExpression candidate)
            => candidate.TableAlias == parent.Alias && candidate.Name == target.Name
                && candidate.Type == target.Type && candidate.TypeMapping == target.TypeMapping;
    }
}
