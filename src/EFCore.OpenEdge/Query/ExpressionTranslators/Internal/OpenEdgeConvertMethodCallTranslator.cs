#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>Translates single-argument scalar conversions and numeric string parsing.</summary>
    public sealed class OpenEdgeConvertMethodCallTranslator(ISqlExpressionFactory sql) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            // Type.GetTypeCode reports an enum's backing type. Leave enum names
            // and nullable fallbacks to EF's converter-aware EnumMethodTranslator.
            if (instance != null && method.Name == nameof(object.ToString) && arguments.Count == 0
                && !instance.Type.IsEnum && (IsNumeric(instance.Type)
                    || Type.GetTypeCode(instance.Type) is TypeCode.SByte or TypeCode.UInt16 or TypeCode.UInt32 or TypeCode.UInt64))
            {
                // Optional navigations and empty scalar queries can make an
                // otherwise non-nullable numeric expression NULL on the server.
                return sql.Coalesce(sql.Convert(instance, typeof(string)), sql.Constant(string.Empty));
            }

            if (instance != null || arguments.Count != 1)
            {
                return null;
            }

            SqlExpression input = arguments[0];
            if (method.Name == nameof(int.Parse) && input.Type == typeof(string) && IsNumeric(method.ReturnType))
            {
                return sql.Convert(input, method.ReturnType);
            }

            if (method.DeclaringType != typeof(Convert))
            {
                return null;
            }

            if (input is SqlUnaryExpression { Type: Type type } unary && type == typeof(object))
            {
                input = unary.Operand;
            }

            Type target = method.ReturnType;
            if (target == input.Type)
            {
                return input;
            }

            if (target == typeof(bool) && IsNumeric(input.Type))
            {
                object? defaultValue = Activator.CreateInstance(input.Type);
                SqlExpression zero = sql.Constant(defaultValue, input.Type, input.TypeMapping);
                return sql.NotEqual(input, zero);
            }

            if (target == typeof(string) && input.Type == typeof(bool))
            {
                SqlExpression yes = sql.Constant(bool.TrueString);
                SqlExpression no = sql.Constant(bool.FalseString);
                CaseWhenClause whenTrue = new CaseWhenClause(input, yes);
                return sql.Case([whenTrue], no);
            }

            if ((IsNumeric(target) || target == typeof(string))
                && (IsNumeric(input.Type) || input.Type == typeof(string) || input.Type == typeof(bool)
                    || (input.Type == typeof(DateTime) && target == typeof(string))))
            {
                if (input.Type == typeof(bool))
                {
                    input = sql.Convert(input, typeof(int));
                }

                return sql.Convert(input, target);
            }

            return null;
        }

        private static bool IsNumeric(Type type)
            => Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64
                or TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }
}
