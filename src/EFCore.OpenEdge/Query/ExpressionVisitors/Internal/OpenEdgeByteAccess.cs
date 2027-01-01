#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Translates unsigned byte reads and searches on configured VARBINARY properties.</summary>
internal static class OpenEdgeByteAccess
{
    internal static Expression ApplyLengthGuard(Expression expression, ISqlExpressionFactory sql)
    {
        if (expression is not SqlBinaryExpression
            {
                OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse,
                Left: SqlBinaryExpression
                {
                    Left: SqlFunctionExpression { IsBuiltIn: true, Name: "LENGTH", Arguments: [ColumnExpression column] },
                    Right: SqlConstantExpression or SqlParameterExpression or ColumnExpression
                } guard,
                Right: SqlBinaryExpression comparison
            } logical || column.Type != typeof(byte[]))
        {
            return expression;
        }

        // OpenEdge may evaluate either side of AND/OR first. Preserve the LINQ
        // short circuit without hiding an invalid index when the guard succeeds.
        SqlExpression test = logical.OperatorType == ExpressionType.AndAlso ? guard : sql.Not(guard);
        return logical.Update(guard, comparison.Update(Protect(comparison.Left), Protect(comparison.Right)));

        SqlExpression Protect(SqlExpression operand)
            => operand switch
            {
                SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast => cast.Update(Protect(cast.Operand)),
                SqlFunctionExpression { Name: OpenEdgeBinaryFunctions.FUNCTION_NAME, Arguments: [ColumnExpression bytes, _] } read
                    when bytes.Equals(column) => sql.Case([new CaseWhenClause(test, read)], null),
                _ => operand
            };
    }

    internal static SqlExpression? Translate(MethodCallExpression call, ExpressionVisitor visitor, ISqlExpressionFactory sql)
    {
        if (call.Method.DeclaringType != typeof(Enumerable) || call.Arguments.Count == 0 || call.Arguments[0].Type != typeof(byte[]))
        {
            return null;
        }

        return (call.Method.Name, call.Arguments.Count) switch
        {
            (nameof(Enumerable.First), 1) => Translate(call.Arguments[0], null, visitor, sql),
            (nameof(Enumerable.ElementAt), 2) => Translate(call.Arguments[0], call.Arguments[1], visitor, sql),
            (nameof(Enumerable.Contains), 2) => Translate(call.Arguments[0], call.Arguments[1], visitor, sql, contains: true),
            _ => null
        };
    }

    internal static SqlExpression? Translate(
        Expression input, Expression? argument, ExpressionVisitor visitor, ISqlExpressionFactory sql, bool contains = false)
    {
        string annotation = contains ? OpenEdgeBinaryFunctions.CONTAINS_ANNOTATION : OpenEdgeBinaryFunctions.ANNOTATION;
        if (input.Type != typeof(byte[]) || visitor.Visit(input) is not ColumnExpression { Column: { } metadata } bytes
            || !string.Equals(bytes.TypeMapping?.StoreTypeNameBase, "varbinary", StringComparison.OrdinalIgnoreCase)
            || !metadata.PropertyMappings.Any(mapping => mapping.Property[annotation] is true))
        {
            return null;
        }

        SqlExpression? value = argument == null ? sql.Constant(0) : visitor.Visit(argument) as SqlExpression;
        if (value == null || value.Type != (contains ? typeof(byte) : typeof(int)))
        {
            return null;
        }

        string? owner = metadata.Table.Schema;
        string name = contains ? OpenEdgeBinaryFunctions.CONTAINS_FUNCTION_NAME : OpenEdgeBinaryFunctions.FUNCTION_NAME;
        Type resultType = contains ? typeof(short) : typeof(byte);
        SqlExpression function = owner == null
            ? sql.Function(name, [bytes, value], true, [true, true], resultType)
            : sql.Function(owner, name, [bytes, value], true, [true, true], resultType);
        return contains ? sql.Equal(function, sql.Constant((short)1)) : function;
    }
}
