#nullable enable

using System;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Keeps SQL NULL out of OpenEdge's native Java argument marshaller.</summary>
internal static class OpenEdgeJsonArguments
{
    internal static CaseExpression? Guard(SqlFunctionExpression function, IRelationalTypeMappingSource mappings)
    {
        if (function is not
            {
                Name: OpenEdgeJsonFunctions.FUNCTION_NAME, Instance: null, TypeMapping: { Converter: null } text,
                Arguments: [ColumnExpression document, SqlExpression path]
            } || function.Type != typeof(string)
            || document.TypeMapping?.Size is not (> 0 and <= OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH))
        {
            return null;
        }

        bool nullablePath = CanBeNull(path);
        if (!document.IsNullable && !nullablePath)
        {
            return null;
        }

        // The SQL worker can exit before the Java null check on multirow reads.
        // Preserve the missing marker even for root paths, and supply safe values
        // to the native bridge if OpenEdge evaluates the ELSE branch eagerly.
        RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
        SqlExpression missing = new SqlUnaryExpression(ExpressionType.Equal, document.IsNullable ? document : path,
            typeof(bool), boolean);
        if (document.IsNullable && nullablePath)
        {
            SqlExpression test = new SqlUnaryExpression(ExpressionType.Equal, path, typeof(bool), boolean);
            missing = new SqlBinaryExpression(ExpressionType.OrElse, missing, test, typeof(bool), boolean);
        }

        SqlExpression input = document.IsNullable ? Coalesce(document, "null", document.TypeMapping.Size.Value, text) : document;
        if (nullablePath)
        {
            int width = path is ColumnExpression { TypeMapping.Size: int size } ? size : OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH + 1;
            path = Coalesce(path, string.Empty, width, text);
        }

        SqlConstantExpression marker = new SqlConstantExpression("0", typeof(string), text);
        return new CaseExpression([new CaseWhenClause(missing, marker)], function.Update(null, [input, path]));
    }

    private static bool CanBeNull(SqlExpression expression)
        => expression switch
        {
            SqlConstantExpression constant => constant.Value == null,
            ColumnExpression column => column.IsNullable,
            SqlParameterExpression parameter => parameter.IsNullable,
            SqlUnaryExpression { OperatorType: ExpressionType.Convert } cast => CanBeNull(cast.Operand),
            SqlBinaryExpression { OperatorType: ExpressionType.Add } binary => CanBeNull(binary.Left) || CanBeNull(binary.Right),
            SqlFunctionExpression function => function.IsNullable,
            _ => true
        };

    private static SqlFunctionExpression Coalesce(SqlExpression input, string fallback, int width, RelationalTypeMapping text)
    {
        // OpenEdge infers the result width from the last COALESCE argument.
        width = Math.Max(width, fallback.Length);
        RelationalTypeMapping variable = text.WithStoreTypeAndSize($"VARCHAR({width})", width);
        SqlConstantExpression literal = new SqlConstantExpression(fallback, typeof(string), text);
        SqlUnaryExpression typed = new SqlUnaryExpression(ExpressionType.Convert, literal, typeof(string), variable);
        return new SqlFunctionExpression("COALESCE", [input, typed], false, [false, false], typeof(string), variable);
    }
}
