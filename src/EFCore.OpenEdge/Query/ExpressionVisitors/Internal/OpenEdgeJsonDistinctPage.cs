#nullable enable

using System.Linq;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Preserves JSON paths across a page followed by DISTINCT.</summary>
internal static class OpenEdgeJsonDistinctPage
{
    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (select is not
            {
                Alias: null, IsDistinct: false, Predicate: null, Having: null, GroupBy.Count: 0,
                Orderings.Count: 0, Limit: null, Offset: null,
                Tables: [SelectExpression
                {
                    Alias: not null, IsDistinct: true, Predicate: null, Having: null, GroupBy.Count: 0,
                    Orderings.Count: 0, Limit: null, Offset: null,
                    Tables: [SelectExpression
                    {
                        Alias: not null, IsDistinct: false, Having: null, GroupBy.Count: 0,
                        Tables: [TableExpressionBase source], Limit: SqlConstantExpression { Value: int and >= 0 } limit
                    } page]
                } distinct]
            })
        {
            return select;
        }

        if (page.Projection.Count == 1)
        {
            return OpenEdgeJsonGrouping.DistinctValuePage(select, distinct, page, sql, mappings);
        }

        // OpenEdge loses the alias of a computed document across these two
        // boundaries. DISTINCT can retain the full document instead only if
        // the primary key of the single source table survives every projection.
        if (distinct.Projection is not [ProjectionExpression field, ProjectionExpression identity]
            || Column(field) is not { } value || value.TableAlias != page.Alias
            || Column(identity) is not { } key || PrimaryTable(page, key) is not { } table
            || page.Projection is not [ProjectionExpression projected, _] || projected.Alias != value.Name
            || OpenEdgeJsonScalar.MatchLookup(projected.Expression) is not { } inner
            || inner.Document.TableAlias != source.Alias || inner.Path.Value is not string prefix || !prefix.StartsWith('/'))
        {
            return select;
        }

        // DISTINCT has no observable order. If a preceding page already
        // bounds this input, an unskipped wider page cannot exclude a row.
        bool entireInput = page.Offset == null && source is SelectExpression input && BoundedBy(input, (int)limit.Value);
        if (!entireInput && page.Orderings.Any(order => order.Expression is not ColumnExpression))
        {
            return select;
        }

        ProjectionExpression[] output = [.. select.Projection];
        bool combined = false;
        for (int i = 0; i < output.Length; i++)
        {
            ProjectionExpression item = output[i];
            if (item.Expression is ColumnExpression column && column.TableAlias == distinct.Alias && column.Name == identity.Alias)
            {
                continue;
            }

            if (OpenEdgeJsonScalar.MatchLookup(item.Expression) is not { } outer
                || outer.Document.TableAlias != distinct.Alias || outer.Document.Name != field.Alias
                || outer.Path.Value is not string suffix || !suffix.StartsWith('/')
                || outer.Token.Schema != null && inner.Token.Schema != null && outer.Token.Schema != inner.Token.Schema)
            {
                return select;
            }

            string path = prefix + suffix;
            if (Encoding.UTF8.GetByteCount(path) > OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH + 1)
            {
                return select;
            }

            bool sensitive = inner.Path.IsSensitive || outer.Path.IsSensitive;
            SqlConstantExpression pointer = (SqlConstantExpression)sql.Constant(path, sensitive, outer.Path.TypeMapping);
            SqlExpression read = OpenEdgeJsonScalar.RebindLookup(item.Expression, (outer.Token, outer.Document, pointer),
                outer.Document, inner.Token.Schema ?? table.Schema, sql);
            output[i] = item.Update(read);
            combined = true;
        }

        if (!combined)
        {
            return select;
        }

        ProjectionExpression document = projected.Update(inner.Document);
        SelectExpression rows = page.Update(page.Tables, page.Predicate, [], null, [document, page.Projection[1]],
            entireInput ? [] : page.Orderings, page.Offset, entireInput ? null : limit);
        SelectExpression documents = distinct.Update([rows], null, [], null, distinct.Projection, [], null, null);
        return select.Update([documents], null, [], null, output, [], null, null);
    }

    private static ColumnExpression? Column(ProjectionExpression projection)
        => projection.Expression is JsonScalarExpression { Path.Count: 0, Json: ColumnExpression column }
            ? column : projection.Expression as ColumnExpression;

    private static TableExpression? PrimaryTable(SelectExpression query, ColumnExpression key)
    {
        while (query.Tables is [TableExpressionBase source] && query.GroupBy.Count == 0
            && query.Alias == key.TableAlias
            && query.Projection.FirstOrDefault(item => item.Alias == key.Name)?.Expression is ColumnExpression reference
            && reference.TableAlias == source.Alias)
        {
            if (source is TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn identity] } } table)
            {
                return reference.Name == identity.Name && !reference.IsNullable ? table : null;
            }

            if (source is not SelectExpression nested)
            {
                break;
            }

            query = nested;
            key = reference;
        }

        return null;
    }

    private static bool BoundedBy(SelectExpression query, int limit)
    {
        while (query.Tables is [SelectExpression inner] && query.Limit == null)
        {
            query = inner;
        }

        return query.Limit is SqlConstantExpression { Value: int rows } && rows >= 0 && rows <= limit;
    }
}
