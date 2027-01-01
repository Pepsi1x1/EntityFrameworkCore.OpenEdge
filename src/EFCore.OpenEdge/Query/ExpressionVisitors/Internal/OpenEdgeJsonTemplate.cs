#nullable enable

using System;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EntityFrameworkCore.OpenEdge.Storage;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Keeps positional parameters outside the Java call, where the OpenEdge driver can bind them.</summary>
internal static class OpenEdgeJsonTemplate
{
    // 14 through 31 are neither legal raw JSON string characters nor whitespace.
    private const int FIRST_MARKER = 31;
    internal const int MAX_SETTERS = FIRST_MARKER - 14 + 1;

    internal static SqlExpression Build(SqlFunctionExpression function, SqlExpression input, SqlConstantExpression size,
        RelationalTypeMapping text, ISqlExpressionFactory sql, Func<SqlParameterExpression, object?> readParameter)
    {
        if (function.Arguments is not { } arguments || (arguments.Count - 2) % 3 != 0)
        {
            throw new InvalidOperationException("Invalid JSON setter arguments.");
        }

        int count = (arguments.Count - 2) / 3;
        StringBuilder paths = new StringBuilder();
        string[] lengths = new string[count];
        SqlExpression[] values = new SqlExpression[count];
        for (int i = 0; i < count; i++)
        {
            if (arguments[1 + 3 * i] is not SqlConstantExpression { Value: string path }
                || arguments[2 + 3 * i] is not SqlConstantExpression { Value: string kind })
            {
                throw new InvalidOperationException("A JSON setter requires a fixed typed path.");
            }

            if (count > 1)
            {
                paths.Append(path.Length.ToString(CultureInfo.InvariantCulture)).Append(':');
            }

            paths.Append(path);
            int remainingDepth = OpenEdgeJsonUpdate.MAX_DEPTH - path.AsSpan().Count('/');
            values[i] = Token(arguments[3 + 3 * i], kind, remainingDepth, text, sql, readParameter, out int length);
            lengths[i] = length.ToString(CultureInfo.InvariantCulture);
        }

        string pointer = paths.ToString();
        if (Encoding.UTF8.GetByteCount(pointer) > OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE)
        {
            throw new InvalidOperationException("The combined JSON setter paths exceed the OpenEdge VARCHAR limit.");
        }

        SqlExpression[] args = [input, sql.Constant(pointer, text), sql.Constant("T", text), sql.Constant(string.Join(',', lengths), text), size];
        const string NAME = OpenEdgeJsonUpdateFunctions.FUNCTION_NAME;
        SqlExpression result = function.Schema == null
            ? sql.Function(NAME, args, false, [false, false, false, false, false], typeof(string), text)
            : sql.Function(function.Schema, NAME, args, false, [false, false, false, false, false], typeof(string), text);

        // Raw controls 14 through 31 cannot occur anywhere in valid JSON. Both
        // the template function and the token serializer validate this invariant.
        for (int i = 0; i < values.Length; i++)
        {
            SqlExpression marker = sql.Function("CHR", [sql.Constant(FIRST_MARKER - i)], false, [false], typeof(string), text);
            result = sql.Function("REPLACE", [result, marker, values[i]], false, [false, false, false], typeof(string), text);
        }

        return result;
    }

    private static SqlExpression Token(SqlExpression value, string kind, int remainingDepth, RelationalTypeMapping text, ISqlExpressionFactory sql,
        Func<SqlParameterExpression, object?> readParameter, out int length)
    {
        object? raw = value switch
        {
            SqlParameterExpression parameter => readParameter(parameter),
            SqlConstantExpression constant => constant.Value,
            _ => throw new InvalidOperationException("Combined JSON setters require constants or parameters.")
        };
        if (raw == null)
        {
            length = 4;
            return sql.Constant("null", text);
        }

        string token;
        RelationalTypeMapping mapping;
        if (kind == "J" && value.TypeMapping is { } structural)
        {
            // EF has already serialized complex properties. A primitive collection
            // uses the converter on its original parameter at command binding.
            object? json = structural.Converter?.ConvertToProvider(raw) ?? raw;
            token = json as string ?? throw new InvalidOperationException("A JSON replacement requires serialized text.");
            mapping = structural;
        }
        else if (value.TypeMapping?.JsonValueReaderWriter is JsonValueReaderWriter writer)
        {
            token = writer.ToJsonString(raw);
            ValueConverter<object, string> converter = new ValueConverter<object, string>(
                item => writer.ToJsonString(item), encoded => writer.FromJsonString(encoded, null)!);
            mapping = (RelationalTypeMapping)text.WithComposedConverter(converter);
        }
        else
        {
            throw new InvalidOperationException("The JSON replacement has no JSON reader/writer.");
        }

        length = Encoding.UTF8.GetByteCount(token);
        if (length > OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH)
        {
            throw new InvalidOperationException("The encoded JSON replacement exceeds the OpenEdge VARCHAR limit.");
        }

        using JsonDocument validated = JsonDocument.Parse(token, new JsonDocumentOptions { MaxDepth = Math.Max(1, remainingDepth) });
        if (remainingDepth == 0 && validated.RootElement.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
        {
            throw new InvalidOperationException("The encoded JSON replacement exceeds the maximum JSON nesting depth.");
        }

        return value is SqlParameterExpression bound
            ? sql.Convert(bound.ApplyTypeMapping(mapping), typeof(string), text)
            : sql.Constant(token, text);
    }
}
