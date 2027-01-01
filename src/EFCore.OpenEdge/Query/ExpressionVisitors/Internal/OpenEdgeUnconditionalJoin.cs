#nullable enable

using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Gives an unconditional outer join in a chain a reference to its right input.</summary>
internal static class OpenEdgeUnconditionalJoin
{
    internal static SelectExpression Rewrite(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Tables.Count < 3)
        {
            return select;
        }

        TableExpressionBase[]? tables = null;
        for (int index = 1; index < select.Tables.Count; index++)
        {
            if (select.Tables[index] is not LeftJoinExpression
                {
                    Table: SelectExpression { Alias: { } alias } source,
                    JoinPredicate: SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.Equal,
                        Left: SqlConstantExpression { Value: 1 or true, TypeMapping.Converter: null },
                        Right: SqlConstantExpression { Value: 1 or true, TypeMapping.Converter: null }
                    } predicate
                } join)
            {
                continue;
            }

            ProjectionExpression? projection = source.Projection.FirstOrDefault(item => item.Alias.Length != 0);
            if (projection == null)
            {
                continue;
            }

            // OpenEdge accepts ON 1 = 1 for a single LEFT JOIN, but requires
            // a column when resolving a chain. Include null projected values
            // and preserve null extension when the right input is empty.
            SqlExpression value = projection.Expression;
            ColumnExpression reference = new ColumnExpression(projection.Alias, alias,
                value.Type, value.TypeMapping, nullable: true);
            SqlBinaryExpression match = new SqlBinaryExpression(ExpressionType.OrElse,
                sql.IsNull(reference), sql.IsNotNull(reference), predicate.Type, predicate.TypeMapping);
            tables ??= [.. select.Tables];
            tables[index] = join.Update(source, match);
        }

        return tables == null ? select : select.Update(tables, select.Predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
    }
}
