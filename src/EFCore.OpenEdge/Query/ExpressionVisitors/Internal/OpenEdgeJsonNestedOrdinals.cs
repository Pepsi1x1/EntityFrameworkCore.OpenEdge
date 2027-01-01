#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Joins both ordinal sources after the inner array has already been lifted.</summary>
internal static class OpenEdgeJsonNestedOrdinals
{
    internal static SelectExpression? Lift(SelectExpression select, int index, SelectExpression pair, ISqlExpressionFactory sql)
    {
        // Only the outer array range may move out of WHERE. Filtering on the
        // child after the LEFT JOIN would change which empty parents survive.
        if (pair is not
            {
                Alias: { } alias, Tables: [FromSqlExpression parents, LeftJoinExpression { Table: FromSqlExpression children } child],
                Offset: null, Limit: null, Having: null, GroupBy.Count: 0, Orderings.Count: 0, IsDistinct: false,
                Predicate: SqlBinaryExpression
                {
                    OperatorType: ExpressionType.LessThan, Left: ColumnExpression ordinal,
                    Right: SqlUnaryExpression
                    {
                        OperatorType: ExpressionType.Convert, Operand: SqlFunctionExpression
                        {
                            Name: OpenEdgeJsonFunctions.FUNCTION_NAME,
                            Arguments: [ColumnExpression document, SqlConstantExpression { Value: string path }]
                        }
                    }
                } range
            }
            || parents.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string parentName
            || children.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string childName
            || ordinal.TableAlias != parents.Alias || ordinal.Name != parentName
            || !path.StartsWith('#') || !OpenEdgeJsonScalar.IsBounded(document)
            || select.Tables.Any(table => Conflicts(table, parents.Alias, children.Alias)))
        {
            return null;
        }

        // The child length and fields are paths in the original document.
        // Mark null-extended positions before SQL generation so the native
        // Java bridge gets a guarded path when either array is absent.
        Positions positions = new Positions(document, ordinal, children.Alias, childName);
        SqlExpression predicate = (SqlExpression)positions.Visit(child.JoinPredicate);
        if (!positions.Valid || !positions.ReadsParent || !positions.ReadsChild)
        {
            return null;
        }

        ColumnExpression marker = ordinal.MakeNullable();
        SqlExpression present = sql.IsNotNull(marker);
        Dictionary<string, SqlExpression> lifted = new Dictionary<string, SqlExpression>(StringComparer.OrdinalIgnoreCase);
        foreach (ProjectionExpression item in pair.Projection)
        {
            SqlExpression value = (SqlExpression)positions.Visit(item.Expression);
            if (!positions.Valid)
            {
                return null;
            }

            lifted.Add(item.Alias, value.Equals(marker) ? marker : sql.Case([new CaseWhenClause(present, value)], null));
        }

        TableExpressionBase[] tables =
        [
            .. select.Tables.Take(index),
            new LeftJoinExpression(parents, range),
            child.Update(children, sql.AndAlso(present, predicate)),
            .. select.Tables.Skip(index + 1)
        ];
        SelectExpression joined = select.Update(tables, select.Predicate, select.GroupBy, select.Having,
            select.Projection, select.Orderings, select.Offset, select.Limit);
        return new OpenEdgeApplyLiftedColumns(alias, lifted).Rewrite(joined);
    }

    private static bool Conflicts(TableExpressionBase table, string parent, string child)
    {
        string? alias = table is JoinExpressionBase join ? join.Table.Alias : table.Alias;
        return string.Equals(alias, parent, StringComparison.OrdinalIgnoreCase)
            || string.Equals(alias, child, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class Positions(ColumnExpression document, ColumnExpression parent, string childAlias, string childName)
        : ExpressionVisitor
    {
        internal bool Valid { get; private set; } = true;
        internal bool ReadsParent { get; private set; }
        internal bool ReadsChild { get; private set; }

        protected override Expression VisitExtension(Expression node)
        {
            switch (node)
            {
                case ColumnExpression column when column.TableAlias == parent.TableAlias && column.Name == parent.Name:
                    this.ReadsParent = true;
                    return column.MakeNullable();
                case ColumnExpression column when column.TableAlias == childAlias && column.Name == childName:
                    this.ReadsChild = true;
                    return column.MakeNullable();
                case ColumnExpression owner when owner.TableAlias == document.TableAlias:
                case SqlConstantExpression or SqlParameterExpression:
                    return node;
                case SqlFunctionExpression { Name: OpenEdgeJsonFunctions.FUNCTION_NAME, Arguments: [ColumnExpression source, SqlExpression path] }
                    when source.Equals(document) && IsPath(path):
                case SqlFunctionExpression { IsBuiltIn: true, Name: "SUBSTRING" or "NULLIF" or "REPLACE" }:
                case SqlBinaryExpression or SqlUnaryExpression or CaseExpression:
                    return base.VisitExtension(node);
                default:
                    this.Valid = false;
                    return node;
            }
        }

        private static bool IsPath(SqlExpression path)
            => path switch
            {
                SqlConstantExpression { Value: string } => true,
                SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: ColumnExpression } => true,
                SqlBinaryExpression { OperatorType: ExpressionType.Add } binary => IsPath(binary.Left) && IsPath(binary.Right),
                _ => false
            };
    }
}
