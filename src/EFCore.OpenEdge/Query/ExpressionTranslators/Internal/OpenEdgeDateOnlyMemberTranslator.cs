#nullable enable

using System;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Translates date and time components and normalizes their OpenEdge result types.
    /// </summary>
    public class OpenEdgeDateOnlyMemberTranslator(ISqlExpressionFactory sql) : IMemberTranslator
    {
        /// <inheritdoc />
        public virtual SqlExpression? Translate(
            SqlExpression? instance,
            MemberInfo member,
            Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            Type? type = member.DeclaringType;
            if (type != typeof(DateOnly) && type != typeof(DateTime) && type != typeof(TimeOnly))
            {
                return null;
            }

            if (instance == null)
            {
                return member.Name switch
                {
                    nameof(DateTime.Now) => sql.Function("NOW", [], false, [], typeof(DateTime)),
                    nameof(DateTime.Today) => sql.Function("CURDATE", [], false, [], typeof(DateTime)),
                    _ => null
                };
            }

            if (member.Name == nameof(DateTime.Date))
            {
                SqlExpression date = sql.Convert(instance, typeof(DateOnly));
                return sql.Convert(date, typeof(DateTime));
            }

            if (member.Name == nameof(DateTime.TimeOfDay))
            {
                return sql.Convert(instance, typeof(TimeSpan));
            }

            string? function = member.Name switch
            {
                nameof(DateOnly.Year) => "YEAR",
                nameof(DateOnly.Month) => "MONTH",
                nameof(DateOnly.Day) => "DAYOFMONTH",
                nameof(DateOnly.DayOfYear) => "DAYOFYEAR",
                nameof(DateOnly.DayOfWeek) => "DAYOFWEEK",
                nameof(DateTime.Hour) => "HOUR",
                nameof(DateTime.Minute) => "MINUTE",
                nameof(DateTime.Second) => "SECOND",
                _ => null
            };

            if (function == null)
            {
                return null;
            }

            // The wire protocol returns Int16 for all these functions except DAYOFYEAR.
            Type resultType = function == "DAYOFYEAR" ? typeof(int) : typeof(short);
            SqlExpression value = sql.Function(function, [instance], true, [true], resultType);
            if (resultType == typeof(short))
            {
                value = sql.Convert(value, typeof(int));
            }

            if (member.Name == nameof(DateOnly.DayOfWeek))
            {
                // Sunday is 1 in OpenEdge and 0 in System.DayOfWeek.
                SqlExpression one = sql.Constant(1);
                return sql.Subtract(value, one);
            }

            return value;
        }
    }
}
