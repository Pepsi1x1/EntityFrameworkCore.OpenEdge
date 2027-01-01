#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Validates EF primitive array mappings and translates scalar operations on individual tokens.</summary>
internal static class OpenEdgePrimitiveCollection
{
    // Even one-digit elements need a separator or bracket each. An index at
    // this bound is necessarily absent, even for the largest VARCHAR column.
    private const int PAST_END = OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE / 2;

    internal static bool SupportsElement(Type element)
    {
        Type type = Nullable.GetUnderlyingType(element) ?? element;
        return type == typeof(short) || type == typeof(int) || type == typeof(long) || type == typeof(decimal)
            || type == typeof(bool) || type == typeof(string) || type == typeof(Guid)
            || type == typeof(DateTime) || type == typeof(DateOnly);
    }

    internal static SelectExpression BindComparison(SelectExpression select, ISqlExpressionFactory sql,
        Func<SqlParameterExpression, object?> readParameter)
    {
        if (select.Tables is not [FromSqlExpression positions] || select.Predicate == null
            || positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is not string ordinal)
        {
            return select;
        }

        SqlExpression predicate = BindPredicate(select.Predicate);
        return ReferenceEquals(predicate, select.Predicate) ? select : select.Update(select.Tables, predicate,
            select.GroupBy, select.Having, select.Projection, select.Orderings, select.Offset, select.Limit);

        SqlExpression BindPredicate(SqlExpression condition)
        {
            if (condition is not SqlBinaryExpression comparison)
            {
                return condition;
            }

            if (comparison.OperatorType is ExpressionType.AndAlso or ExpressionType.OrElse)
            {
                return comparison.Update(BindPredicate(comparison.Left), BindPredicate(comparison.Right));
            }

            bool reverse = comparison.Left is SqlParameterExpression;
            SqlExpression element = reverse ? comparison.Right : comparison.Left;
            SqlExpression bound = reverse ? comparison.Left : comparison.Right;
            if (comparison.OperatorType is not (ExpressionType.Equal or ExpressionType.NotEqual
                    or ExpressionType.GreaterThan or ExpressionType.LessThan or ExpressionType.GreaterThanOrEqual
                    or ExpressionType.LessThanOrEqual)
                || bound is not SqlParameterExpression { TypeMapping: not null } parameter
                || element is not JsonScalarExpression
                {
                    Json: ColumnExpression document, Path: [{ ArrayIndex: ColumnExpression index }]
                }
                || index.TableAlias != positions.Alias || index.Name != ordinal || !IsBoundedArray(document)
                || element.Type != parameter.Type)
            {
                return condition;
            }

            // Even a typed marker inside this correlated predicate yields 7481.
            // Use the parameter's mapped SQL literal and disable command caching
            // through readParameter. No other runtime values are specialized.
            object? value = readParameter(parameter);
            if (value is string text && text.Contains('\0'))
            {
                return condition;
            }

            SqlExpression literal = sql.Constant(value, parameter.Type, sensitive: true, parameter.TypeMapping);
            return reverse ? comparison.Update(literal, element) : comparison.Update(element, literal);
        }
    }

    internal static SqlExpression? Translate(
        MethodCallExpression call, ExpressionVisitor visitor, ISqlExpressionFactory sql)
    {
        Type? owner = call.Method.DeclaringType;
        if (owner != typeof(Queryable) && owner != typeof(Enumerable))
        {
            return null;
        }

        string operation = call.Method.Name;
        bool indexed = operation is nameof(Queryable.ElementAt) or nameof(Queryable.ElementAtOrDefault);
        bool first = operation is nameof(Queryable.First) or nameof(Queryable.FirstOrDefault);
        if ((!indexed && !first && operation is not (nameof(Queryable.Contains) or nameof(Queryable.Any) or nameof(Queryable.Count)))
            || call.Arguments.Count != (indexed || operation == nameof(Queryable.Contains) ? 2 : 1)
            || (indexed && call.Arguments[1].Type != typeof(int)))
        {
            return null;
        }

        // Leave entity navigations and other query roots for EF to translate
        // before attempting to bind a collection as a scalar column.
        if (call.Method.GetGenericArguments() is not [Type element] || !SupportsElement(element))
        {
            return null;
        }

        Expression source = call.Arguments[0];
        Expression? take = ExtractPage(ref source, nameof(Queryable.Take));
        Expression? skip = ExtractPage(ref source, nameof(Queryable.Skip));
        if (source is MethodCallExpression { Method.Name: nameof(Queryable.AsQueryable), Arguments: [Expression input] } query
            && query.Method.DeclaringType == typeof(Queryable))
        {
            source = input;
        }

        // Only visit the mapped property. Other operators, parameters, and inline
        // values have their own ordering, filtering, and binding semantics.
        if (source is not MemberExpression
            && !(source is MethodCallExpression property && property.Method.DeclaringType == typeof(EF)
                && property.Method.Name == nameof(EF.Property)))
        {
            return null;
        }

        if (visitor.Visit(source) is not ColumnExpression { TypeMapping: { } mapping } column)
        {
            return null;
        }

        if (!IsScalarArray(mapping))
        {
            // Quoted array values can contain commas, escapes and brackets.
            // Resolve their exact position with the JSON parser instead.
            if ((!first && !indexed) || skip != null || take != null || !IsBoundedArray(column)
                || mapping.ElementTypeMapping is not RelationalTypeMapping itemMapping
                || element.IsValueType && Nullable.GetUnderlyingType(element) == null
                    && operation is nameof(Queryable.FirstOrDefault) or nameof(Queryable.ElementAtOrDefault))
            {
                return null;
            }

            SqlExpression? position = first ? sql.Constant(0) : visitor.Visit(call.Arguments[1]) as SqlExpression;
            return position == null ? null : new JsonScalarExpression(column,
                [new PathSegment(sql.ApplyDefaultTypeMapping(position))], itemMapping.ClrType, itemMapping, nullable: true);
        }

        SqlExpression list = Delimit(column, sql);
        if (skip != null)
        {
            if (visitor.Visit(skip) is not SqlExpression offset)
            {
                return null;
            }

            list = Slice(list, offset, skip: true, sql);
        }

        if (take != null)
        {
            if (visitor.Visit(take) is not SqlExpression limit)
            {
                return null;
            }

            list = Slice(list, limit, skip: false, sql);
        }

        if (operation == nameof(Queryable.Contains))
        {
            return visitor.Visit(call.Arguments[1]) is SqlExpression item ? Contains(list, item, sql) : null;
        }

        if (first || indexed)
        {
            SqlExpression? index = first ? sql.Constant(0) : visitor.Visit(call.Arguments[1]) as SqlExpression;
            bool useDefault = operation is nameof(Queryable.ElementAtOrDefault) or nameof(Queryable.FirstOrDefault);
            return index == null ? null : Element(list, index, element, useDefault, sql);
        }

        return Cardinality(list, operation == nameof(Queryable.Any), sql);
    }

    private static Expression? ExtractPage(ref Expression source, string method)
    {
        if (source is not MethodCallExpression { Arguments: [Expression collection, Expression count] } call
            || call.Method.Name != method || count.Type != typeof(int)
            || (call.Method.DeclaringType != typeof(Queryable) && call.Method.DeclaringType != typeof(Enumerable)))
        {
            return null;
        }

        source = collection;
        return count;
    }

    private static SqlExpression Cardinality(SqlExpression list, bool anyOnly, ISqlExpressionFactory sql)
    {
        SqlExpression length = Length(list, sql);
        SqlExpression zero = sql.Constant(0);
        SqlExpression boundaries = sql.Constant(2);
        SqlExpression size = sql.Coalesce(length, zero);
        SqlExpression any = sql.GreaterThan(size, boundaries);
        if (anyOnly)
        {
            return any;
        }

        // Every separator belongs to the outer array. The nonempty check keeps
        // [] distinct from a single element, including a single JSON null.
        SqlExpression values = Replace(list, ",", string.Empty, sql);
        SqlExpression withoutSeparators = Length(values, sql);
        SqlExpression separators = sql.Subtract(length, withoutSeparators);
        SqlExpression one = sql.Constant(1);
        SqlExpression count = sql.Subtract(separators, one);
        CaseWhenClause nonempty = new CaseWhenClause(any, count);
        return sql.Case([nonempty], zero);
    }

    internal static (ColumnExpression Document, IReadOnlyList<PathSegment> Path)? Bind(SqlExpression source)
    {
        if (source is ColumnExpression column && IsBoundedArray(column))
        {
            return (column, []);
        }

        // The outer document defines the physical bound. A nested collection
        // has no column of its own and must retain the full path to its owner.
        if (source is JsonScalarExpression { Json: ColumnExpression document, Path.Count: > 0,
                TypeMapping: { } mapping } array && OpenEdgeJsonScalar.IsBounded(document)
            && IsSupportedArray(mapping)
            && array.Path.All(part => part.ArrayIndex is null or SqlConstantExpression or SqlParameterExpression))
        {
            return (document, array.Path);
        }

        return null;
    }

    internal static bool IsBoundedArray(ColumnExpression column)
        => column.TypeMapping is { Size: > 0 and <= OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH } mapping
            && IsSupportedArray(mapping);

    private static bool IsSupportedArray(RelationalTypeMapping mapping)
    {
        if (mapping.ElementTypeMapping is not { } element
            || !string.Equals(mapping.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // The provider stores Guid values as their canonical string representation.
        // Other conversions may use a different spelling, scale or JSON token type.
        if (element.Converter != null)
        {
            return mapping.Converter is CollectionToJsonStringConverter<Guid> or CollectionToJsonStringConverter<Guid?>
                && element.Converter is GuidToStringConverter
                && element.JsonValueReaderWriter is JsonConvertedValueReaderWriter<Guid, string>;
        }

        return mapping.Converter switch
        {
            CollectionToJsonStringConverter<short> or CollectionToJsonStringConverter<short?>
                => element.JsonValueReaderWriter is JsonInt16ReaderWriter,
            CollectionToJsonStringConverter<long> or CollectionToJsonStringConverter<long?>
                => element.JsonValueReaderWriter is JsonInt64ReaderWriter,
            CollectionToJsonStringConverter<decimal> or CollectionToJsonStringConverter<decimal?>
                => element.JsonValueReaderWriter is JsonDecimalReaderWriter,
            CollectionToJsonStringConverter<string> => element.JsonValueReaderWriter is JsonStringReaderWriter,
            CollectionToJsonStringConverter<DateOnly> or CollectionToJsonStringConverter<DateOnly?>
                => element.JsonValueReaderWriter is JsonDateOnlyReaderWriter,
            CollectionToJsonStringConverter<DateTime> or CollectionToJsonStringConverter<DateTime?>
                => element.JsonValueReaderWriter is JsonDateTimeReaderWriter,
            _ => IsScalarArray(mapping)
        };
    }

    internal static bool IsScalarArray(RelationalTypeMapping mapping)
    {
        // Quoted strings, custom JSON writers and nested arrays can all contain
        // delimiters in an element. Never apply a token search to those mappings.
        if (!string.Equals(mapping.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase)
            || mapping.ElementTypeMapping is not { Converter: null } element)
        {
            return false;
        }

        return mapping.Converter switch
        {
            CollectionToJsonStringConverter<int> or CollectionToJsonStringConverter<int?>
                => element.JsonValueReaderWriter is JsonInt32ReaderWriter,
            CollectionToJsonStringConverter<bool> or CollectionToJsonStringConverter<bool?>
                => element.JsonValueReaderWriter is JsonBoolReaderWriter,
            _ => false
        };
    }

    internal static SqlExpression Compact(ColumnExpression column, ISqlExpressionFactory sql)
    {
        SqlExpression result = Replace(column, " ", string.Empty, sql);
        SqlExpression empty = sql.Constant(string.Empty);
        ReadOnlySpan<int> whitespaceCodes = [9, 10, 13];
        foreach (int code in whitespaceCodes)
        {
            SqlExpression character = sql.Constant(code);
            SqlExpression whitespace = sql.Function("CHR", [character], false, [false], typeof(string));
            result = sql.Function("REPLACE", [result, whitespace, empty], true, [true, false, false], typeof(string));
        }

        return result;
    }

    internal static SqlExpression Delimit(ColumnExpression column, ISqlExpressionFactory sql)
    {
        SqlExpression result = Compact(column, sql);
        // Replace the two brackets in place. Each value (even the first and
        // last) is now delimited on both sides without growing a full VARCHAR.
        SqlExpression left = Replace(result, "[", ",", sql);
        return Replace(left, "]", ",", sql);
    }

    private static SqlExpression Length(SqlExpression value, ISqlExpressionFactory sql)
    {
        // REPLACE can yield a right-padded character result on OpenEdge.
        SqlExpression trimmed = sql.Function("RTRIM", [value], true, [true], typeof(string));
        return sql.Function("LENGTH", [trimmed], true, [true], typeof(int));
    }

    private static SqlExpression Replace(SqlExpression value, string oldText, string newText, ISqlExpressionFactory sql)
    {
        SqlExpression before = sql.Constant(oldText);
        SqlExpression after = sql.Constant(newText);
        return sql.Function("REPLACE", [value, before, after], true, [true, false, false], typeof(string));
    }

    private static SqlExpression Slice(SqlExpression list, SqlExpression count, bool skip, ISqlExpressionFactory sql)
    {
        // Keep the delimiter at the boundary for subsequent searches. A missing
        // boundary means an empty suffix for Skip or the entire input for Take.
        SqlExpression bounded = Bound(count, index: false, sql);
        SqlExpression boundary = Delimiter(list, bounded, 1, sql);
        SqlExpression zero = sql.Constant(0);
        SqlExpression found = sql.Function("NULLIF", [boundary, zero], true, [false, false], typeof(int));
        if (skip)
        {
            return sql.Function("SUBSTRING", [list, found], true, [true, true], typeof(string));
        }

        SqlExpression length = Length(list, sql);
        SqlExpression end = sql.Coalesce(found, length);
        SqlExpression one = sql.Constant(1);
        return sql.Function("SUBSTRING", [list, one, end], true, [true, false, true], typeof(string));
    }

    internal static SqlExpression Bound(SqlExpression value, bool index, ISqlExpressionFactory sql)
    {
        // Negative Skip/Take counts behave as zero. A negative element index
        // cannot identify a row. Bound before adding to avoid Int32 overflow.
        int negative = index ? PAST_END : 0;
        if (value is SqlConstantExpression { Value: int number } constant)
        {
            int bounded = number < 0 ? negative : Math.Min(number, PAST_END);
            return sql.Constant(bounded, constant.IsSensitive);
        }

        SqlExpression zero = sql.Constant(0);
        SqlExpression maximum = sql.Constant(PAST_END);
        SqlExpression fallback = index ? maximum : zero;
        SqlExpression below = sql.LessThan(value, zero);
        SqlExpression above = sql.GreaterThan(value, maximum);
        CaseWhenClause negativeValue = new CaseWhenClause(below, fallback);
        CaseWhenClause largeValue = new CaseWhenClause(above, maximum);
        return sql.Case([negativeValue, largeValue], value);
    }

    internal static SqlExpression Delimiter(SqlExpression list, SqlExpression index, int offset, ISqlExpressionFactory sql)
    {
        SqlExpression occurrence;
        if (index is SqlConstantExpression { Value: int number } constant)
        {
            occurrence = sql.Constant(number + offset, constant.IsSensitive);
        }
        else
        {
            SqlExpression adjustment = sql.Constant(offset);
            occurrence = sql.Add(index, adjustment);
        }

        SqlExpression comma = sql.Constant(",");
        SqlExpression one = sql.Constant(1);
        return sql.Function("INSTR", [list, comma, one, occurrence], true, [true, false, false, true], typeof(int));
    }

    private static SqlExpression Element(
        SqlExpression list, SqlExpression index, Type element, bool useDefault, ISqlExpressionFactory sql)
    {
        SqlExpression bounded = Bound(index, index: true, sql);
        SqlExpression before = Delimiter(list, bounded, 1, sql);
        SqlExpression after = Delimiter(list, bounded, 2, sql);
        SqlExpression one = sql.Constant(1);
        SqlExpression zero = sql.Constant(0);
        SqlExpression start = sql.Add(before, one);
        SqlExpression span = sql.Subtract(after, before);
        SqlExpression distance = sql.Subtract(span, one);
        // Missing and empty elements produce an empty substring, never a
        // negative length. Strip both missing and JSON null before converting.
        SqlExpression size = sql.Function("GREATEST", [zero, distance], true, [false, true], typeof(int));
        SqlExpression text = sql.Function("SUBSTRING", [list, start, size], true, [true, true, true], typeof(string));
        SqlExpression empty = sql.Constant(string.Empty);
        SqlExpression trimmed = sql.Function("RTRIM", [text], true, [true], typeof(string));
        // NULLIF also produces null from non-null inputs, so its null test
        // cannot be simplified to a null test on the document.
        SqlExpression token = sql.Function("NULLIF", [trimmed, empty], true, [false, false], typeof(string));
        SqlExpression literalNull = sql.Constant("null");
        SqlExpression scalar = sql.Function("NULLIF", [token, literalNull], true, [false, false], typeof(string));
        SqlExpression value;
        if (element == typeof(bool) || element == typeof(bool?))
        {
            // Translate JSON boolean literals to the numeric input required by BIT.
            SqlExpression yes = sql.Constant("true");
            SqlExpression no = sql.Constant("false");
            SqlExpression isTrue = sql.Equal(scalar, yes);
            SqlExpression isFalse = sql.Equal(scalar, no);
            CaseWhenClause trueValue = new CaseWhenClause(isTrue, one);
            CaseWhenClause falseValue = new CaseWhenClause(isFalse, zero);
            value = sql.Case([trueValue, falseValue], null);
        }
        else
        {
            value = sql.Convert(scalar, typeof(int));
        }

        if (useDefault && Nullable.GetUnderlyingType(element) == null)
        {
            value = sql.Coalesce(value, zero);
        }

        return element == typeof(bool) || element == typeof(bool?) ? sql.Convert(value, typeof(bool)) : value;
    }

    internal static SqlExpression? FirstOccurrence(ColumnExpression document, ColumnExpression ordinal,
        ISqlExpressionFactory sql)
        => DistinctPosition(document, ordinal, sql, null, last: false);

    internal static SqlExpression? DistinctPosition(ColumnExpression document, ColumnExpression ordinal,
        ISqlExpressionFactory sql, SqlConstantExpression? offset, bool last)
    {
        if (document.TypeMapping is not { } mapping || !IsBoundedArray(document) || !IsScalarArray(mapping))
        {
            return null;
        }

        // Search for a complete token, including both surrounding commas. This
        // treats repeated JSON nulls as equal and distinguishes 1 from 11.
        SqlExpression list = Replace(Delimit(document, sql), "-0", "0", sql);
        SqlExpression start = Delimiter(list, ordinal, 1, sql);
        SqlExpression end = Delimiter(list, ordinal, 2, sql);
        SqlExpression span = sql.Add(sql.Subtract(end, start), sql.Constant(1));
        // OpenEdge can evaluate this expression before testing the array bound.
        SqlExpression size = sql.Function("GREATEST", [sql.Constant(0), span], true, [false, true], typeof(int));
        // INSTR returns zero for a missing delimiter. SUBSTRING still requires
        // a positive start if OpenEdge evaluates it before the rank predicate.
        SqlExpression safeStart = sql.Function("GREATEST", [sql.Constant(1), start], true, [false, true], typeof(int));
        SqlExpression token = sql.Function("SUBSTRING", [list, safeStart, size], true, [true, true, true], typeof(string));
        if (last)
        {
            // Start at the trailing comma, which is also the next token's
            // leading comma. Adjacent equal values must match here too.
            SqlExpression from = sql.Function("GREATEST", [sql.Constant(1), end], true, [false, true], typeof(int));
            SqlExpression suffix = sql.Function("SUBSTRING", [list, from], true, [true, true], typeof(string));
            SqlExpression next = sql.Function("LOCATE", [token, suffix], true, [true, true], typeof(int));
            return sql.Equal(next, sql.Constant(0));
        }

        if (offset is { Value: int and > 0 })
        {
            // A duplicate that appeared only before Skip is new within the
            // page. Search from the first retained delimiter instead.
            SqlExpression bounded = Bound(offset, index: false, sql);
            SqlExpression boundary = Delimiter(list, bounded, 1, sql);
            SqlExpression one = sql.Constant(1);
            SqlExpression begin = sql.Function("GREATEST", [one, boundary], true, [false, true], typeof(int));
            list = sql.Function("SUBSTRING", [list, begin], true, [true, true], typeof(string));
            SqlExpression relative = sql.Subtract(start, begin);
            start = sql.Add(relative, one);
        }

        SqlExpression first = sql.Function("LOCATE", [token, list], true, [true, true], typeof(int));
        return sql.Equal(first, start);
    }

    private static SqlExpression? Contains(SqlExpression values, SqlExpression item, ISqlExpressionFactory sql)
    {
        SqlExpression? needle = Token(item, sql);
        if (needle == null)
        {
            return null;
        }

        // A JSON integer can spell zero as -0.
        SqlExpression list = Replace(values, "-0", "0", sql);
        SqlExpression position = sql.Function("LOCATE", [needle, list], true, [false, true], typeof(int));
        SqlExpression zero = sql.Constant(0);
        SqlExpression found = sql.Coalesce(position, zero);
        return sql.GreaterThan(found, zero);
    }

    private static SqlExpression? Token(SqlExpression value, ISqlExpressionFactory sql)
    {
        if (value is SqlConstantExpression constant)
        {
            string? literal = constant.Value switch
            {
                null => "null",
                bool flag => flag ? "true" : "false",
                int number => number.ToString(CultureInfo.InvariantCulture),
                _ => null
            };
            return literal == null ? null : sql.Constant("," + literal + ",");
        }

        if (value is not (ColumnExpression or SqlParameterExpression) || value.TypeMapping?.Converter != null)
        {
            return null;
        }

        SqlExpression token;
        if (value.Type == typeof(int))
        {
            SqlExpression comma = sql.Constant(",");
            SqlExpression text = sql.Convert(value, typeof(string));
            SqlExpression end = sql.Function("RTRIM", [text], true, [true], typeof(string));
            SqlExpression digits = sql.Function("LTRIM", [end], true, [true], typeof(string));
            SqlExpression prefix = sql.Function("CONCAT", [comma, digits], true, [false, true], typeof(string));
            token = sql.Function("CONCAT", [prefix, comma], true, [true, false], typeof(string));
        }
        else if (value.Type == typeof(bool))
        {
            SqlExpression yes = sql.Constant(",true,");
            SqlExpression no = sql.Constant(",false,");
            CaseWhenClause whenTrue = new CaseWhenClause(value, yes);
            token = sql.Case([whenTrue], no);
        }
        else
        {
            return null;
        }

        SqlExpression missing = sql.IsNull(value);
        SqlExpression literalNull = sql.Constant(",null,");
        CaseWhenClause whenNull = new CaseWhenClause(missing, literalNull);
        return sql.Case([whenNull], token);
    }
}
