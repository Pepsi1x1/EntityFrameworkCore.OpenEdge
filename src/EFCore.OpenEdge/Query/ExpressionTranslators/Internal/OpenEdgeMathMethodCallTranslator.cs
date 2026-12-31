#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Maps the supported numeric methods to OpenEdge SQL functions.
    /// </summary>
    public sealed class OpenEdgeMathMethodCallTranslator(ISqlExpressionFactory sql) : IMethodCallTranslator
    {
        /// <inheritdoc />
        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method.DeclaringType != typeof(Math) && method.DeclaringType != typeof(decimal))
            {
                return null;
            }

            string? function = method.Name switch
            {
                nameof(Math.Abs) => "ABS",
                nameof(Math.Sign) => "SIGN",
                nameof(Math.Ceiling) => "CEILING",
                nameof(Math.Floor) => "FLOOR",
                nameof(Math.Pow) => "POWER",
                nameof(Math.Sqrt) => "SQRT",
                nameof(Math.Log10) => "LOG10",
                nameof(Math.Exp) => "EXP",
                nameof(Math.Cos) => "COS",
                nameof(Math.Sin) => "SIN",
                nameof(Math.Tan) => "TAN",
                nameof(Math.Acos) => "ACOS",
                nameof(Math.Asin) => "ASIN",
                nameof(Math.Atan) => "ATAN",
                nameof(Math.Atan2) => "ATAN2",
                _ => null
            };

            if (function == null)
            {
                return null;
            }

            if (function == "ATAN2")
            {
                // OpenEdge's ATAN2 expects (x, y), while Math.Atan2 takes (y, x).
                arguments = [arguments[1], arguments[0]];
            }

            // FLOOR and CEILING have an INT result even with DECIMAL and DOUBLE inputs.
            Type type = function is "FLOOR" or "CEILING" ? typeof(int) : method.ReturnType;
            IEnumerable<bool> nullability = Enumerable.Repeat(true, arguments.Count);
            SqlExpression result = sql.Function(function, arguments, true, nullability, type);
            return type == method.ReturnType ? result : sql.Convert(result, method.ReturnType);
        }
    }
}
