#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Reads nested JSON after joining a page of documents.</summary>
internal static class OpenEdgeJsonPage
{
    internal static SelectExpression? ProjectAfterJoin(SelectExpression select, ISqlExpressionFactory sql)
    {
        // A Java expression in the projection of a joined FETCH can terminate
        // the SQL worker. Preserve the page and its order, and evaluate the path
        // on the selected document only after the optional join.
        if (select is not
            {
                Alias: null, IsDistinct: false, Predicate: null, GroupBy.Count: 0, Having: null,
                Tables: [TableExpression parent, OuterApplyExpression
                {
                    Table: SelectExpression
                    {
                        Alias: { } alias, Tables: [TableExpression table], Limit: not null,
                        IsDistinct: false, GroupBy.Count: 0, Having: null
                    } page
                } apply]
            }
            || select.Orderings.Any(order => order.Expression is not ColumnExpression column || column.TableAlias != parent.Alias))
        {
            return null;
        }

        ProjectionExpression[]? documents = null;
        Dictionary<string, SqlExpression>? values = null;
        for (int i = 0; i < page.Projection.Count; i++)
        {
            ProjectionExpression projection = page.Projection[i];
            if (OpenEdgeJsonScalar.MatchLookup(projection.Expression) is not { } lookup)
            {
                continue;
            }

            ColumnExpression source = lookup.Document;
            if (source.TableAlias != table.Alias || projection.Alias.Length == 0)
            {
                return null;
            }

            documents ??= [.. page.Projection];
            documents[i] = projection.Update(source);
            ColumnExpression document = new ColumnExpression(projection.Alias, alias, source.Type, source.TypeMapping, nullable: true);
            values ??= [];
            values[projection.Alias] = OpenEdgeJsonScalar.RebindLookup(projection.Expression, lookup, document, table.Schema, sql);
        }

        if (documents == null || values == null)
        {
            return null;
        }

        ProjectionExpression[] output = [.. select.Projection];
        for (int i = 0; i < output.Length; i++)
        {
            ProjectionExpression item = output[i];
            SqlExpression projected = item.Expression is JsonScalarExpression { Path.Count: 0 } json ? json.Json : item.Expression;
            if (projected is not ColumnExpression column)
            {
                return null;
            }

            if (column.TableAlias == alias && values.TryGetValue(column.Name, out SqlExpression? value))
            {
                output[i] = item.Update(item.Expression is JsonScalarExpression original ? original.Update(value) : value);
            }
        }

        SelectExpression sourcePage = page.Update(page.Tables, page.Predicate, [], null, documents,
            page.Orderings, page.Offset, page.Limit);
        return select.Update([parent, apply.Update(sourcePage)], null, [], null, output,
            select.Orderings, select.Offset, select.Limit);
    }
}
