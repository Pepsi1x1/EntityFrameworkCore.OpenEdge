#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Groups by a JSON scalar without sorting or hashing a Java function result in OpenEdge.</summary>
internal static class OpenEdgeJsonGrouping
{
    internal static SelectExpression Rewrite(
        SelectExpression select, ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        if (select.Tables is [SelectExpression groupedRows, LeftJoinExpression { Table: SelectExpression page } join])
        {
            return FirstByPrimaryKey(select, groupedRows, page, join.JoinPredicate, sql);
        }

        // EF pushes non-column grouping keys into a derived SELECT. Only a single
        // unpaged physical table gives us a unique identity for every input row.
        if (select.Tables is not [SelectExpression source]
            || select.IsDistinct || select.Predicate != null || select.Having != null
            || select.Offset != null || select.Limit != null
            || source.IsDistinct || source.GroupBy.Count != 0 || source.Having != null
            || source.Offset != null || source.Limit != null || source.Orderings.Count != 0
            || source.Tables is not [TableExpression { Table: ITable { PrimaryKey: { } primaryKey } } table]
            || !CanRepeat(source.Predicate, table.Alias))
        {
            return select;
        }

        if (select.GroupBy.Count == 0)
        {
            return RewriteRank(select, source, table, primaryKey.Columns, sql);
        }

        if (select.GroupBy is not [ColumnExpression group] || source.Projection is not [ProjectionExpression projection]
            || source.Alias != group.TableAlias || projection.Alias != group.Name
            || projection.Expression.Type != group.Type || !IsJsonKey(projection.Expression, table))
        {
            return select;
        }

        SqlExpression key = projection.Expression;
        OrderingExpression[] orderings = new OrderingExpression[select.Orderings.Count];
        for (int i = 0; i < orderings.Length; i++)
        {
            OrderingExpression ordering = select.Orderings[i];
            if (!group.Equals(ordering.Expression))
            {
                return select;
            }

            orderings[i] = ordering.Update(key);
        }

        TableExpression member = CreateMember(table, table.Alias);
        SqlExpression? earlier = ComparePrimaryKey(primaryKey.Columns, table, member, sql, null);
        if (earlier == null)
        {
            return select;
        }

        // Both subqueries can use the same independent alias. Compare the typed values,
        // including the case where both JSON paths are absent or explicitly null.
        MemberAlias rebinder = new MemberAlias(table, member);
        SelectExpression candidates = (SelectExpression)source.Clone(null, rebinder);
        SqlExpression memberKey = candidates.Projection[0].Expression;
        SqlExpression match = GroupMatch(candidates, memberKey, key, sql);

        List<ProjectionExpression>? counts = null;
        string groupedAlias = string.Equals(table.Alias, "oe_counts", StringComparison.OrdinalIgnoreCase)
            ? "oe_totals" : "oe_counts";
        ProjectionExpression[] output = new ProjectionExpression[select.Projection.Count];
        for (int i = 0; i < output.Length; i++)
        {
            ProjectionExpression item = select.Projection[i];
            if (group.Equals(item.Expression))
            {
                output[i] = item.Update(key);
            }
            else if (item.Expression is SqlFunctionExpression
                {
                    IsBuiltIn: true, Name: "COUNT", Arguments: [SqlFragmentExpression { Sql: "*" }]
                } aggregate)
            {
                if (primaryKey.Columns.Count == 1)
                {
                    counts ??= new List<ProjectionExpression>();
                    string name = "oe_count_" + i.ToString(CultureInfo.InvariantCulture);
                    counts.Add(new ProjectionExpression(aggregate, name));
                    ColumnExpression total = new ColumnExpression(
                        name, groupedAlias, aggregate.Type, aggregate.TypeMapping, nullable: false);
                    output[i] = item.Update(total);
                }
                else
                {
                    ScalarSubqueryExpression total = CountRows(candidates, match, aggregate);
                    output[i] = item.Update(total);
                }
            }
            else if (item.Expression is ScalarSubqueryExpression scalar)
            {
                SqlExpression? value = source.Predicate == null
                    ? ProjectRepresentative(scalar.Subquery, group, key, table, sql) : null;
                value ??= RebindGroupKey(scalar, group, key, table.Alias);
                if (value == null)
                {
                    return select;
                }

                output[i] = item.Update(value);
            }
            else
            {
                return select;
            }
        }

        if (counts != null)
        {
            InnerJoinExpression groups = JoinCounts(
                source, table, member, primaryKey.Columns[0], match, groupedAlias, counts, sql);
            return select.Update([table, groups], null, [], null, output, orderings, null, null);
        }

        // Keep precisely the least primary key in each group. COUNT above deliberately
        // uses all matching rows, including those excluded by this anti-join.
        SqlExpression predecessor = sql.AndAlso(earlier, match);
        SelectExpression prior = candidates.Update(candidates.Tables, predecessor, [], null, [], [], null, null);
        RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
        ExistsExpression exists = new ExistsExpression(prior, boolean);
        SqlExpression representative = sql.Not(exists);
        if (source.Predicate != null)
        {
            representative = sql.AndAlso(source.Predicate, representative);
        }

        return select.Update(source.Tables, representative, [], null, output, orderings, null, null);
    }

    internal static SelectExpression DistinctValuePage(SelectExpression select, SelectExpression distinct, SelectExpression page,
        ISqlExpressionFactory sql, IRelationalTypeMappingSource mappings)
    {
        // The value alone defines the group. A primary key must not be added
        // to DISTINCT, since different documents can contain the same value.
        if (distinct is not { Alias: { } alias, Projection: [ProjectionExpression field] }
            || field.Expression is not ColumnExpression column || column.TableAlias != page.Alias
            || page is not
            {
                Tables: [TableExpression { Table: ITable { PrimaryKey.Columns: [IColumn identity] } } table],
                Projection: [ProjectionExpression { Expression: { } key } value],
                Offset: null, Limit: SqlConstantExpression { Value: int take } limit,
                Orderings: [OrderingExpression { Expression: ColumnExpression id } order]
            }
            || id.IsNullable || id.TableAlias != table.Alias || id.Name != identity.Name
            || column.Name != value.Alias || key.Type != typeof(string) || column.Type != key.Type
            || !IsJsonKey(key, table) || !CanRepeat(page.Predicate, table.Alias))
        {
            return select;
        }

        ColumnExpression projected = new ColumnExpression(field.Alias, alias, column.Type, column.TypeMapping, column.IsNullable);
        GroupReference replace = new GroupReference(projected, key, table.Alias);
        ProjectionExpression[] output = [.. select.Projection];
        for (int i = 0; i < output.Length; i++)
        {
            if (!OpenEdgeAggregateScope.IsLocal(output[i].Expression, alias))
            {
                return select;
            }

            output[i] = replace.VisitAndConvert(output[i], nameof(DistinctValuePage));
        }

        if (!replace.Valid || !replace.Replaced)
        {
            return select;
        }

        // Every predecessor of a row in an unskipped prefix is in the same
        // prefix. Count all predecessors for Take, then reject the row only
        // if an earlier value matches, including the pair of NULL values.
        TableExpression member = CreateMember(table, table.Alias);
        MemberAlias rebind = new MemberAlias(table, member);
        SelectExpression candidates = (SelectExpression)page.Clone(null, rebind);
        ColumnExpression previous = KeyColumn(identity, member);
        SqlExpression earlier = order.IsAscending ? sql.LessThan(previous, id) : sql.GreaterThan(previous, id);
        SqlExpression prior = candidates.Predicate == null ? earlier : sql.AndAlso(candidates.Predicate, earlier);
        RelationalTypeMapping number = mappings.GetMapping(typeof(long));
        SqlExpression count = sql.Function("COUNT", [sql.Fragment("*")], false, [false], typeof(long), number);
        SqlExpression rank = CountRows(candidates, prior, count);
        SqlExpression within = sql.LessThan(rank, sql.Constant((long)take, limit.IsSensitive, number));
        SqlExpression match = GroupMatch(candidates, candidates.Projection[0].Expression, key, sql);
        SelectExpression duplicate = candidates.Update(candidates.Tables, sql.AndAlso(earlier, match), [], null, [], [], null, null);
        SqlExpression first = sql.Not(new ExistsExpression(duplicate, mappings.GetMapping(typeof(bool))));
        SqlExpression filter = sql.AndAlso(within, first);
        filter = page.Predicate == null ? filter : sql.AndAlso(page.Predicate, filter);
        return select.Update(page.Tables, filter, [], null, output, [], null, null);
    }

    private static SelectExpression FirstByPrimaryKey(
        SelectExpression select, SelectExpression groups, SelectExpression page, SqlExpression join, ISqlExpressionFactory sql)
    {
        // EF builds two branches for ordered First. The least primary key already
        // retained by the left branch is the only row with rank one on the right.
        if (!IsPlainSelect(select) || select.Predicate != null || !IsPlainSelect(groups) || !IsPlainSelect(page)
            || join is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
            }
            || groups.Tables is not [TableExpression { Table: ITable { PrimaryKey.Columns: [{ IsNullable: false } id] } } table]
            || groups.Projection is not [ProjectionExpression grouped] || groups.Alias != left.TableAlias
            || grouped.Alias != left.Name || JsonLookup(grouped.Expression, table.Alias, table.Schema) is not { } outer
            || groups.Predicate is not SqlUnaryExpression
            {
                OperatorType: ExpressionType.Not, Operand: ExistsExpression { Subquery: { } prior }
            }
            || prior.Projection.Count != 0 || page.Tables is not [SelectExpression ranked]
            || !IsPlainSelect(ranked) || ranked.Predicate != null || ranked.Tables is not [SelectExpression source]
            || !IsPlainSelect(source) || source.Predicate != null || source.Tables is not [TableExpression rows]
            || !ReferenceEquals(rows.Table, table.Table) || FirstRankCount(page, ranked) is not { } count
            || InputColumn(page, right) is not { } key || InputColumn(ranked, key) is not { } partition
            || ProjectedValue(source, partition) is not { } value || value.Type != grouped.Expression.Type
            || value.NodeType != grouped.Expression.NodeType
            || value.TypeMapping?.StoreType != grouped.Expression.TypeMapping?.StoreType
            || JsonLookup(value, rows.Alias, rows.Schema) is not { } inner
            || outer.Document.Name != inner.Document.Name || !object.Equals(outer.Path.Value, inner.Path.Value)
            || !MatchesBoundary(prior, table, id, grouped.Expression, null, source, sql)
            || !MatchesBoundary(count, rows, id, value, partition, source, sql))
        {
            return select;
        }

        // Plain equality leaves the right side of a LEFT JOIN empty for a null
        // group key. Preserve that null extension for every projected member.
        SqlExpression? present = left.IsNullable ? sql.IsNotNull(grouped.Expression) : null;
        ProjectionExpression[] output = new ProjectionExpression[select.Projection.Count];
        for (int i = 0; i < output.Length; i++)
        {
            ProjectionExpression item = select.Projection[i];
            SqlExpression projected = item.Expression is JsonScalarExpression { Path.Count: 0 } json ? json.Json : item.Expression;
            if (projected is not ColumnExpression column || InputColumn(page, column) is not { } rankedColumn
                || InputColumn(ranked, rankedColumn) is not { } original || InputColumn(source, original) is not { } physical
                || physical.TableAlias != rows.Alias)
            {
                return select;
            }

            ColumnExpression direct = new ColumnExpression(
                physical.Name, table.Alias, physical.Column, column.Type, column.TypeMapping, column.IsNullable);
            SqlExpression result = direct;
            if (present != null)
            {
                CaseWhenClause matched = new CaseWhenClause(present, direct);
                result = sql.Case([matched], null);
            }

            if (item.Expression is JsonScalarExpression document)
            {
                result = document.Update(result);
            }

            output[i] = item.Update(result);
        }

        return select.Update(groups.Tables, groups.Predicate, [], null, output, [], null, null);
    }

    private static bool IsPlainSelect(SelectExpression query)
        => !query.IsDistinct && query.Limit == null && query.Offset == null && query.Having == null
            && query.Orderings.Count == 0 && query.GroupBy.Count == 0;

    private static SelectExpression? FirstRankCount(SelectExpression page, SelectExpression ranked)
    {
        if (page.Predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.LessThanOrEqual, Left: ColumnExpression position,
                Right: SqlConstantExpression { Value: 1 or 1L }
            }
            || position.TableAlias != ranked.Alias || ranked.Projection is not [.., { Expression: ScalarSubqueryExpression rank }]
            || ranked.Projection[^1].Alias != position.Name
            || rank.Subquery.Projection is not [{ Expression: SqlFunctionExpression
                { IsBuiltIn: true, Name: "COUNT", Arguments: [SqlFragmentExpression { Sql: "*" }] } }])
        {
            return null;
        }

        return rank.Subquery;
    }

    private static bool MatchesBoundary(
        SelectExpression candidates, TableExpression table, IColumn id, SqlExpression key, ColumnExpression? partition,
        SelectExpression source, ISqlExpressionFactory sql)
    {
        // Require precisely the anti-join's strict predecessor and the rank's
        // inclusive predecessor. Additional filters could change the first row.
        if (!IsPlainSelect(candidates) || candidates.Tables is not [TableExpression member]
            || !ReferenceEquals(member.Table, table.Table)
            || candidates.Predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.AndAlso,
                Left: SqlBinaryExpression { Left: ColumnExpression candidate, Right: ColumnExpression current } order
            } predicate
            || candidate.Name != id.Name || candidate.TableAlias != member.Alias)
        {
            return false;
        }

        if (partition == null)
        {
            if (order.OperatorType != ExpressionType.LessThan || current.Name != id.Name || current.TableAlias != table.Alias)
            {
                return false;
            }
        }
        else if (order.OperatorType != ExpressionType.LessThanOrEqual || current.TableAlias != source.Alias
            || !ProjectsColumn(source, current, table, id))
        {
            return false;
        }

        SqlExpression currentKey = key;
        if (partition != null)
        {
            if (predicate.Right is not SqlBinaryExpression
                {
                    OperatorType: ExpressionType.OrElse,
                    Left: SqlBinaryExpression { OperatorType: ExpressionType.Equal, Right: ColumnExpression projected }
                } || !SameColumn(partition, projected))
            {
                return false;
            }

            currentKey = projected;
        }

        MemberAlias rebinder = new MemberAlias(table, member);
        SqlExpression candidateKey = (SqlExpression)rebinder.Visit(key);
        SqlExpression expected = GroupMatch(source, candidateKey, currentKey, sql);
        return expected.Equals(predicate.Right);
    }

    private static ColumnExpression? InputColumn(SelectExpression source, ColumnExpression reference)
        => ProjectedValue(source, reference) switch
        {
            ColumnExpression column => column,
            JsonScalarExpression { Path.Count: 0, Json: ColumnExpression column } => column,
            _ => null
        };

    private static SqlExpression? ProjectedValue(SelectExpression source, ColumnExpression reference)
    {
        if (reference.TableAlias == source.Alias)
        {
            foreach (ProjectionExpression item in source.Projection)
            {
                if (item.Alias == reference.Name)
                {
                    return item.Expression;
                }
            }
        }

        return null;
    }

    private static InnerJoinExpression JoinCounts(
        SelectExpression source, TableExpression table, TableExpression member, IColumn identity,
        SqlExpression match, string groupedAlias, List<ProjectionExpression> counts, ISqlExpressionFactory sql)
    {
        // A correlated COUNT can make OpenEdge index an entire outer JSON document
        // in a temporary table. Group the self-join on the physical key instead.
        string alias = string.Equals(table.Alias, "oe_anchor", StringComparison.OrdinalIgnoreCase)
            ? "oe_base" : "oe_anchor";
        TableExpression anchor = table.WithAlias(alias);
        MemberAlias rebinder = new MemberAlias(table, anchor);
        SelectExpression groups = (SelectExpression)source.Clone(groupedAlias, rebinder);
        SqlExpression matchingRows = (SqlExpression)rebinder.Visit(match);
        InnerJoinExpression members = new InnerJoinExpression(member, matchingRows);

        ColumnExpression anchorId = KeyColumn(identity, anchor);
        ColumnExpression memberId = KeyColumn(identity, member);
        SqlExpression first = sql.Function("MIN", [memberId], false, [false], memberId.Type, memberId.TypeMapping);
        SqlExpression representative = sql.Equal(first, anchorId);
        counts.Insert(0, new ProjectionExpression(anchorId, "oe_id"));

        // The anchor's WHERE and member's ON both apply the original filter. Only
        // eligible representatives can join back to the table by its unique key.
        groups = groups.Update([anchor, members], groups.Predicate, [anchorId], representative, counts, [], null, null);
        ColumnExpression groupedId = new ColumnExpression(
            "oe_id", groupedAlias, anchorId.Type, anchorId.TypeMapping, nullable: false);
        ColumnExpression outerId = KeyColumn(identity, table);
        SqlExpression byId = sql.Equal(groupedId, outerId);
        return new InnerJoinExpression(groups, byId);
    }

    private static ColumnExpression KeyColumn(IColumn column, TableExpression table)
        => new ColumnExpression(
            column.Name, table.Alias, column, column.ProviderClrType, column.StoreTypeMapping, nullable: false);

    private static SelectExpression RewriteRank(
        SelectExpression select, SelectExpression source, TableExpression table,
        IReadOnlyList<IColumn> columns, ISqlExpressionFactory sql)
    {
        // First and Skip/Take use ROW_NUMBER in a separate branch of the join.
        // Keep the derived projection intact, including any whole JSON documents.
        if (select.Projection is not [.., { Expression: RowNumberExpression row }]
            || row.Partitions is not [ColumnExpression partition] || partition.TableAlias != source.Alias
            || row.Orderings.Count != columns.Count)
        {
            return select;
        }

        int keyIndex = -1;
        for (int i = 0; i < source.Projection.Count; i++)
        {
            ProjectionExpression projected = source.Projection[i];
            if (projected.Alias == partition.Name && projected.Expression.Type == partition.Type
                && IsJsonKey(projected.Expression, table))
            {
                keyIndex = i;
            }
            else if (projected.Expression is not (ColumnExpression
                or JsonScalarExpression { Path.Count: 0, Json: ColumnExpression }))
            {
                return select;
            }
        }

        if (keyIndex < 0)
        {
            return select;
        }

        ColumnExpression[] current = new ColumnExpression[columns.Count];
        for (int i = 0; i < columns.Count; i++)
        {
            if (row.Orderings[i] is not { IsAscending: true, Expression: ColumnExpression ordered }
                || ordered.TableAlias != source.Alias || !ProjectsColumn(source, ordered, table, columns[i]))
            {
                return select;
            }

            current[i] = ordered;
        }

        TableExpression member = CreateMember(table, partition.TableAlias);
        SqlExpression? throughCurrent = ComparePrimaryKey(columns, table, member, sql, current);
        if (throughCurrent == null)
        {
            return select;
        }

        MemberAlias rebinder = new MemberAlias(table, member);
        SelectExpression candidates = (SelectExpression)source.Clone(null, rebinder);
        SqlExpression memberKey = candidates.Projection[keyIndex].Expression;
        SqlExpression match = GroupMatch(candidates, memberKey, partition, sql);
        SqlExpression filter = sql.AndAlso(throughCurrent, match);
        SqlExpression all = sql.Fragment("*");
        SqlExpression count = sql.Function("COUNT", [all], false, [false], row.Type, row.TypeMapping);
        ScalarSubqueryExpression rank = CountRows(candidates, filter, count);
        List<ProjectionExpression> output = new List<ProjectionExpression>(select.Projection);
        output[^1] = output[^1].Update(rank);
        return select.Update(select.Tables, null, [], null, output, select.Orderings, null, null);
    }

    private static bool ProjectsColumn(
        SelectExpression source, ColumnExpression ordered, TableExpression table, IColumn key)
    {
        foreach (ProjectionExpression projected in source.Projection)
        {
            if (projected.Alias == ordered.Name && projected.Expression is ColumnExpression column)
            {
                return column.TableAlias == table.Alias && column.Name == key.Name && column.Type == ordered.Type;
            }
        }

        return false;
    }

    private static TableExpression CreateMember(TableExpression table, string outerAlias)
    {
        string alias = string.Equals(outerAlias, "oe_group", StringComparison.OrdinalIgnoreCase)
            ? "oe_member" : "oe_group";
        return table.WithAlias(alias);
    }

    private static SqlExpression GroupMatch(
        SelectExpression candidates, SqlExpression memberKey, SqlExpression key, ISqlExpressionFactory sql)
    {
        SqlExpression same = sql.Equal(memberKey, key);
        SqlExpression memberNull = sql.IsNull(memberKey);
        SqlExpression keyNull = sql.IsNull(key);
        SqlExpression bothNull = sql.AndAlso(memberNull, keyNull);
        SqlExpression match = sql.OrElse(same, bothNull);
        if (candidates.Predicate != null)
        {
            match = sql.AndAlso(candidates.Predicate, match);
        }

        return match;
    }

    private static ScalarSubqueryExpression CountRows(
        SelectExpression candidates, SqlExpression match, SqlExpression aggregate)
    {
        ProjectionExpression count = new ProjectionExpression(aggregate, string.Empty);
        SelectExpression query = candidates.Update(candidates.Tables, match, [], null, [count], [], null, null);
        return new ScalarSubqueryExpression(query);
    }

    private static SqlExpression? ProjectRepresentative(
        SelectExpression query, ColumnExpression group, SqlExpression key, TableExpression table, ISqlExpressionFactory sql)
    {
        // An unordered First can choose the representative we already selected. A
        // second correlated JSON lookup inside FETCH FIRST can crash the SQL worker.
        if (query.Limit is not SqlConstantExpression { Value: 1 or 1L } || query.Offset != null
            || query.Orderings.Count != 0 || query.IsDistinct || query.GroupBy.Count != 0 || query.Having != null
            || query.Tables is not [SelectExpression { Tables: [TableExpression member] } source]
            || source.IsDistinct || source.Predicate != null || source.GroupBy.Count != 0 || source.Having != null
            || source.Orderings.Count != 0 || source.Offset != null || source.Limit != null
            || !ReferenceEquals(member.Table, table.Table)
            || string.Equals(source.Alias, group.TableAlias, StringComparison.OrdinalIgnoreCase)
            || !MatchesOnlyGroup(query.Predicate, group, key, table, source, member))
        {
            return null;
        }

        SqlExpression projected = query.Projection[0].Expression;
        if (projected is ColumnExpression column)
        {
            return RepresentativeColumn(source, member, column, table);
        }

        if (JsonLookup(projected, source.Alias, table.Schema) is not { } lookup
            || RepresentativeColumn(source, member, lookup.Document, table) is not { } document)
        {
            return null;
        }

        return OpenEdgeJsonScalar.RebindLookup(projected, lookup, document, table.Schema, sql);
    }

    private static ColumnExpression? RepresentativeColumn(
        SelectExpression source, TableExpression member, ColumnExpression column, TableExpression table)
    {
        if (column.TableAlias != source.Alias)
        {
            return null;
        }

        foreach (ProjectionExpression item in source.Projection)
        {
            if (item.Alias != column.Name)
            {
                continue;
            }

            SqlExpression value = item.Expression is JsonScalarExpression { Path.Count: 0 } json ? json.Json : item.Expression;
            if (value is ColumnExpression physical && physical.TableAlias == member.Alias)
            {
                return new ColumnExpression(
                    physical.Name, table.Alias, physical.Column, column.Type, column.TypeMapping, column.IsNullable);
            }
        }

        return null;
    }

    private static bool MatchesOnlyGroup(
        SqlExpression? predicate, ColumnExpression group, SqlExpression key, TableExpression table,
        SelectExpression source, TableExpression member)
    {
        // Require the entire null-safe correlation. A member filter or a different
        // document/path would give First a different set of eligible rows.
        if (predicate is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.OrElse,
                Left: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                },
                Right: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.AndAlso,
                    Left: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression firstNull },
                    Right: SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression secondNull }
                }
            }
            || !(SameColumn(left, firstNull) && SameColumn(right, secondNull)
                || SameColumn(right, firstNull) && SameColumn(left, secondNull))
            || JsonLookup(key, table.Alias, table.Schema) is not { } outer)
        {
            return false;
        }

        ColumnExpression inner = SameColumn(left, group) ? right : left;
        if (inner.TableAlias != source.Alias || !(SameColumn(left, group) || SameColumn(right, group)))
        {
            return false;
        }

        foreach (ProjectionExpression item in source.Projection)
        {
            if (item.Alias == inner.Name)
            {
                return item.Expression.Type == key.Type && item.Expression.NodeType == key.NodeType
                    && JsonLookup(item.Expression, member.Alias, member.Schema) is { } lookup
                    && lookup.Document.Name == outer.Document.Name && object.Equals(lookup.Path.Value, outer.Path.Value);
            }
        }

        return false;
    }

    private static bool SameColumn(ColumnExpression left, ColumnExpression right)
        => left.TableAlias == right.TableAlias && left.Name == right.Name && left.Type == right.Type;

    private static SqlExpression? RebindGroupKey(
        ScalarSubqueryExpression scalar, ColumnExpression group, SqlExpression key, string outerAlias)
    {
        // First over a group is correlated on the projected key. Keep the inner
        // ordering, paging and null semantics, replacing only the outer references.
        SelectExpression query = scalar.Subquery;
        if (query.Predicate == null || query.GroupBy.Count != 0 || query.Having != null
            || query.Tables is not ([TableExpression] or [SelectExpression { Tables: [TableExpression] }]))
        {
            return null;
        }

        GroupReference visitor = new GroupReference(group, key, outerAlias);
        SelectExpression result = (SelectExpression)visitor.Visit(query);
        if (!visitor.Valid || !visitor.Replaced)
        {
            return null;
        }

        ScalarSubqueryExpression updated = scalar.Update(result);
        return updated.ApplyTypeMapping(scalar.TypeMapping);
    }

    private static bool IsJsonKey(SqlExpression expression, TableExpression table)
        => JsonLookup(expression, table.Alias, table.Schema) != null;

    private static (SqlFunctionExpression Token, ColumnExpression Document, SqlConstantExpression Path)? JsonLookup(
        SqlExpression expression, string? alias, string? schema)
        => OpenEdgeJsonScalar.MatchLookup(expression) is { } lookup
            && (lookup.Token.Schema == null || lookup.Token.Schema == schema) && lookup.Document.TableAlias == alias
                ? lookup : null;

    private static bool CanRepeat(SqlExpression? expression, string alias)
        => expression switch
        {
            null or SqlConstantExpression or SqlParameterExpression => true,
            ColumnExpression column => column.TableAlias == alias,
            SqlUnaryExpression unary => CanRepeat(unary.Operand, alias),
            SqlBinaryExpression binary => CanRepeat(binary.Left, alias) && CanRepeat(binary.Right, alias),
            _ => false
        };

    private static SqlExpression? ComparePrimaryKey(
        IReadOnlyList<IColumn> columns, TableExpression table, TableExpression member,
        ISqlExpressionFactory sql, IReadOnlyList<ColumnExpression>? rankedColumns)
    {
        SqlExpression? result = null;
        for (int i = columns.Count - 1; i >= 0; i--)
        {
            IColumn column = columns[i];
            if (column.IsNullable)
            {
                return null;
            }

            ColumnExpression current = rankedColumns?[i] ?? KeyColumn(column, table);
            ColumnExpression candidate = KeyColumn(column, member);
            // Ranks are one-based, so the final component includes the current row.
            // The representative check needs strictly earlier rows instead.
            if (result == null)
            {
                result = rankedColumns == null
                    ? sql.LessThan(candidate, current) : sql.LessThanOrEqual(candidate, current);
            }
            else
            {
                SqlExpression less = sql.LessThan(candidate, current);
                SqlExpression equal = sql.Equal(candidate, current);
                SqlExpression tie = sql.AndAlso(equal, result);
                result = sql.OrElse(less, tie);
            }
        }

        return result;
    }

    private sealed class GroupReference(ColumnExpression group, SqlExpression key, string outerAlias) : ExpressionVisitor
    {
        internal bool Valid { get; private set; } = true;
        internal bool Replaced { get; private set; }

        protected override Expression VisitExtension(Expression node)
        {
            // A local alias matching either name would capture the old or new reference.
            if (node is TableExpressionBase { Alias: { } alias }
                && (string.Equals(alias, group.TableAlias, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(alias, outerAlias, StringComparison.OrdinalIgnoreCase)))
            {
                this.Valid = false;
                return node;
            }

            if (node is ColumnExpression column)
            {
                if (column.TableAlias == group.TableAlias && column.Name == group.Name && column.Type == group.Type)
                {
                    this.Replaced = true;
                    return key;
                }

                if (string.Equals(column.TableAlias, group.TableAlias, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(column.TableAlias, outerAlias, StringComparison.OrdinalIgnoreCase))
                {
                    this.Valid = false;
                }

                return node;
            }

            if (node is ScalarSubqueryExpression or ExistsExpression or SqlFragmentExpression)
            {
                this.Valid = false;
                return node;
            }

            return base.VisitExtension(node);
        }
    }

    private sealed class MemberAlias(TableExpression table, TableExpression member) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (ReferenceEquals(node, table))
            {
                return member;
            }

            if (node is ColumnExpression column && column.TableAlias == table.Alias)
            {
                return new ColumnExpression(
                    column.Name, member.Alias, column.Column, column.Type, column.TypeMapping, column.IsNullable);
            }

            return base.VisitExtension(node);
        }
    }
}
