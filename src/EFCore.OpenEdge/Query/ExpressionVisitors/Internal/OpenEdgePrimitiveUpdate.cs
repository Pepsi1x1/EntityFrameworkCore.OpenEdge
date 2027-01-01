#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Replaces one existing element of a mapped JSON integer array without rewriting other tokens.</summary>
internal static class OpenEdgePrimitiveUpdate
{
    internal static JsonScalarExpression? Bind(MethodCallExpression call, Func<Expression, SqlExpression?> translate)
    {
        if (call.Method.DeclaringType != typeof(Queryable) || call.Method.Name != nameof(Queryable.ElementAt)
            || call.Arguments is not [MethodCallExpression { Arguments: [MethodCallExpression property] } source, Expression index]
            || source.Method.DeclaringType != typeof(Queryable) || source.Method.Name != nameof(Queryable.AsQueryable)
            || property.Method.DeclaringType != typeof(EF) || property.Method.Name != nameof(EF.Property)
            || index.Type != typeof(int) || call.Type != typeof(int) && call.Type != typeof(int?)
            || translate(property) is not { TypeMapping.ElementTypeMapping: RelationalTypeMapping element } array
            || translate(index) is not { } position || position is not (SqlConstantExpression or SqlParameterExpression))
        {
            return null;
        }

        bool nullable = call.Type == typeof(int?);
        if (array is JsonScalarExpression { Json: ColumnExpression document } nested
            && OpenEdgeJsonScalar.IsBounded(document) && position is SqlConstantExpression)
        {
            return new JsonScalarExpression(document, [.. nested.Path, new PathSegment(position)], element.ClrType, element, nullable);
        }

        return array is ColumnExpression column && IsIntegerArray(column)
            ? new JsonScalarExpression(column, [new PathSegment(position)], element.ClrType, element, nullable)
            : null;
    }

    internal static SqlExpression? Rewrite(
        Expression target, SqlExpression value, RelationalQueryableMethodTranslatingExpressionVisitorDependencies dependencies)
    {
        if (target is not JsonScalarExpression { Json: ColumnExpression column, Path: [{ ArrayIndex: { } index }] }
            || !IsIntegerArray(column) || value is not (SqlConstantExpression or SqlParameterExpression)
            || value.TypeMapping?.Converter != null || value.Type != typeof(int) && value.Type != typeof(int?))
        {
            return null;
        }

        ISqlExpressionFactory sql = dependencies.SqlExpressionFactory;
        SqlExpression bounded = OpenEdgePrimitiveCollection.Bound(index, index: true, sql);
        SqlExpression list = OpenEdgePrimitiveCollection.Delimit(column, sql);
        SqlExpression before = OpenEdgePrimitiveCollection.Delimiter(list, bounded, 1, sql);
        SqlExpression after = OpenEdgePrimitiveCollection.Delimiter(list, bounded, 2, sql);
        SqlExpression one = sql.Constant(1);
        SqlExpression present = sql.GreaterThan(after, sql.Add(before, one));

        // Brackets and commas are single characters in both representations.
        // Keep the two delimiters and splice only the space between them.
        SqlExpression text = OpenEdgePrimitiveCollection.Compact(column, sql);
        SqlExpression prefix = sql.Function("SUBSTRING", [text, one, before], true, [true, false, true], typeof(string));
        SqlExpression suffix = sql.Function("SUBSTRING", [text, after], true, [true, true], typeof(string));
        SqlExpression end = sql.Function("RTRIM", [suffix], true, [true], typeof(string));
        RelationalTypeMapping digits = dependencies.TypeMappingSource.GetMapping(typeof(string)).WithStoreTypeAndSize("VARCHAR(11)", 11);
        SqlExpression number = sql.Convert(value, typeof(string), digits);
        SqlExpression token = sql.Coalesce(number, sql.Constant("null"));
        SqlExpression start = sql.Function("CONCAT", [prefix, token], true, [true, false], typeof(string));
        SqlExpression result = sql.Function("CONCAT", [start, end], true, [true, true], typeof(string));

        // No token for an empty array, a negative or an out-of-bounds index.
        // Return the original column, including any insignificant whitespace.
        return sql.Case([new CaseWhenClause(present, result)], column);
    }

    private static bool IsIntegerArray(ColumnExpression column)
        => column.TypeMapping is { Size: > 0 and <= OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE } mapping
            && mapping.ElementTypeMapping?.ClrType == typeof(int) && OpenEdgePrimitiveCollection.IsScalarArray(mapping);
}
