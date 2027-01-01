#nullable enable

using System;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Adapts scalar conversions to the OpenEdge timestamp parser and result row size limits.</summary>
internal static class OpenEdgeScalarConversion
{
    private const int SCALAR_TEXT_SIZE = 128;

    internal static SqlExpression Rewrite(SqlUnaryExpression conversion, ISqlExpressionFactory sql,
        IRelationalTypeMappingSource mappings)
    {
        SqlExpression value = conversion.Operand;
        if (conversion.Type == typeof(DateTime) && OpenEdgeOffsetText.IsMapped(value))
        {
            return OpenEdgeOffsetText.Local(value, sql);
        }

        if (conversion.TypeMapping is OpenEdgeTimestampTimezoneTypeMapping { Converter: null }
            && value.Type == typeof(DateTime))
        {
            // OpenEdge rejects a direct CAST between zoned and local timestamps.
            // With no suffix, TO_TIMESTAMP_TZ uses the session's local offset.
            RelationalTypeMapping text = mappings.GetMapping("varchar(32)");
            SqlExpression local = sql.Convert(value, typeof(string), text);
            return Timestamp(local, conversion.TypeMapping, sql);
        }

        if (conversion.Type == typeof(string)
            && conversion.TypeMapping is { Size: > SCALAR_TEXT_SIZE, Converter: null } target
            && target.StoreTypeNameBase.Equals("varchar", StringComparison.OrdinalIgnoreCase)
            && HasBoundedText(value))
        {
            // ODBC reserves the declared maximum width for every result column.
            // Several full-width numeric casts overflow its row buffer even when
            // their actual text is short. Never narrow character or binary data.
            RelationalTypeMapping bounded = target.WithStoreTypeAndSize($"VARCHAR({SCALAR_TEXT_SIZE})", SCALAR_TEXT_SIZE);
            return new SqlUnaryExpression(ExpressionType.Convert, value, typeof(string), bounded);
        }

        return conversion;
    }

    internal static SqlBinaryExpression BindTimestamp(SqlBinaryExpression comparison, ISqlExpressionFactory sql)
    {
        if (OpenEdgeOffsetText.IsMapped(comparison.Left) || OpenEdgeOffsetText.IsMapped(comparison.Right))
        {
            return comparison.Update(OpenEdgeOffsetText.Instant(comparison.Left, sql),
                OpenEdgeOffsetText.Instant(comparison.Right, sql));
        }

        bool first = comparison.Left is SqlParameterExpression;
        SqlExpression other = first ? comparison.Right : comparison.Left;
        if (other is not SqlFunctionExpression { IsBuiltIn: true, Name: "TO_TIMESTAMP_TZ" }
            || (first ? comparison.Left : comparison.Right) is not SqlParameterExpression
                { TypeMapping: OpenEdgeTimestampTimezoneTypeMapping { Converter: null } mapping } parameter)
        {
            return comparison;
        }

        // The driver sends DateTimeOffset values as text. A computed timestamp,
        // unlike a column, cannot supply the type of the parameter marker.
        SqlExpression typed = Timestamp(parameter, mapping, sql);
        return first ? comparison.Update(typed, other) : comparison.Update(other, typed);
    }

    private static SqlExpression Timestamp(SqlExpression value, RelationalTypeMapping target, ISqlExpressionFactory sql)
        => sql.Function("TO_TIMESTAMP_TZ", [value], true, [true], typeof(DateTimeOffset), target);

    private static bool HasBoundedText(SqlExpression value)
    {
        Type type = value.TypeMapping?.Converter?.ProviderClrType ?? value.Type;
        return type == typeof(DateTimeOffset) || type == typeof(DateOnly) || type == typeof(TimeOnly)
            || type == typeof(TimeSpan) || type == typeof(Guid)
            || Type.GetTypeCode(type) is TypeCode.Boolean or TypeCode.DateTime
                or TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16
                or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64
                or TypeCode.Decimal or TypeCode.Double or TypeCode.Single;
    }
}
