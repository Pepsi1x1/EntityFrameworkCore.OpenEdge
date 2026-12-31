#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>Translates membership in enum collections converted with a direct string.Join call.</summary>
    internal sealed class OpenEdgeDelimitedEnumContainsTranslator(
        ISqlExpressionFactory sql,
        IRelationalTypeMappingSource mappings) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method.DeclaringType != typeof(Enumerable) || method.Name != nameof(Enumerable.Contains)
                || arguments.Count != 2 || !arguments[1].Type.IsEnum
                || arguments[1] is not (SqlConstantExpression or SqlParameterExpression))
            {
                return null;
            }

            SqlExpression collection = arguments[0];
            SqlExpression item = arguments[1];
            LambdaExpression? conversion = collection.TypeMapping?.Converter?.ConvertToProviderExpression;
            if (conversion?.Body is not MethodCallExpression join
                || join.Method.DeclaringType != typeof(string) || join.Method.Name != nameof(string.Join)
                || join.Arguments.Count != 2 || join.Arguments[1] != conversion.Parameters[0]
                || join.Arguments[0] is not ConstantExpression separator
                || item.Type.IsDefined(typeof(FlagsAttribute), false))
            {
                return null;
            }

            // Only separators which cannot appear in a name or a numeric enum value are unambiguous.
            string? delimiter = separator.Value?.ToString();
            if (delimiter is not { Length: 1 } || char.IsLetterOrDigit(delimiter[0]) || delimiter[0] is '_' or '-')
            {
                return null;
            }

            RelationalTypeMapping? text = mappings.FindMapping(item.Type, "varchar");
            if (text?.Converter?.ProviderClrType != typeof(string))
            {
                return null;
            }

            SqlExpression token = sql.ApplyTypeMapping(item, text);
            SqlExpression boundary = sql.Constant(delimiter);
            SqlExpression search = this.Surround(token, boundary);
            SqlExpression list = this.Surround(collection, boundary);
            SqlExpression position = sql.Function("LOCATE", [search, list], true, [true, true], typeof(int));
            return sql.GreaterThan(position, sql.Constant(0));
        }

        private SqlExpression Surround(SqlExpression value, SqlExpression boundary)
        {
            SqlExpression prefix = sql.Function("CONCAT", [boundary, value], true, [false, true], typeof(string));
            return sql.Function("CONCAT", [prefix, boundary], true, [true, false], typeof(string));
        }
    }
}
