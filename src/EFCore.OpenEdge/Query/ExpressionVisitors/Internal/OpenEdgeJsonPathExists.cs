#nullable enable

using System;
using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Translates SQL/JSON path existence for bounded string, owned and complex documents.</summary>
internal static class OpenEdgeJsonPathExists
{
    internal static SqlExpression? Translate(MethodCallExpression call, ExpressionVisitor visitor, ISqlExpressionFactory sql)
    {
        if (call.Method.DeclaringType != typeof(RelationalDbFunctionsExtensions)
            || call.Method.Name != nameof(RelationalDbFunctionsExtensions.JsonPathExists)
            || call.Arguments is not [_, Expression input, ConstantExpression { Value: string path }]
            || path.Length == 0 || path[0] != '$')
        {
            return null;
        }

        StringBuilder pointer = new StringBuilder("+");
        if (Bind(input, visitor, pointer) is not { } document || !AppendPath(pointer, path))
        {
            return null;
        }

        // A null terminator or an oversized literal can truncate the path
        // before it reaches the function, potentially matching another key.
        string encoded = pointer.ToString();
        if (encoded.Contains('\0') || Encoding.UTF8.GetByteCount(encoded) > OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH + 1)
        {
            return null;
        }

        SqlExpression request = sql.ApplyDefaultTypeMapping(sql.Constant(encoded));
        if (request.TypeMapping is not { } text)
        {
            return null;
        }

        SqlExpression token = OpenEdgeJsonScalar.Lookup(document, request, sql, text);
        // A JSON null is present. A SQL-null document has no path.
        SqlExpression result = sql.Coalesce(token, sql.Constant("0", text));
        return sql.Equal(result, sql.Constant("11", text));
    }

    private static ColumnExpression? Bind(Expression input, ExpressionVisitor visitor, StringBuilder pointer)
    {
        if (input is UnaryExpression { NodeType: ExpressionType.Convert } cast && cast.Type == typeof(object))
        {
            input = cast.Operand;
        }

        // A complex property has not yet been reduced to a scalar argument
        // when EF dispatches method calls. Bind it through the owner's projection.
        if (input is MemberExpression { Expression: StructuralTypeShaperExpression owner } member
            && owner.StructuralType.FindComplexProperty(member.Member.Name) is IComplexProperty property
            && visitor.Visit(owner.ValueBufferExpression) is StructuralTypeProjectionExpression projection)
        {
            input = projection.BindComplexProperty(property);
        }

        if (input is StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression query }
            && OpenEdgeJsonScalar.IsBounded(query.JsonColumn))
        {
            foreach (PathSegment segment in query.Path)
            {
                if (segment.PropertyName is string name)
                {
                    AppendProperty(pointer, name);
                }
                else if (segment.ArrayIndex is SqlConstantExpression { Value: int index })
                {
                    pointer.Append("/I").Append(index.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    return null;
                }
            }

            return query.JsonColumn;
        }

        return input.Type == typeof(string) && visitor.Visit(input) is ColumnExpression
            {
                TypeMapping: { Converter: null, Size: > 0 and <= OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH } mapping
            } column && string.Equals(mapping.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase)
                ? column
                : null;
    }

    private static bool AppendPath(StringBuilder pointer, string path)
    {
        int position = 1;
        while (position < path.Length)
        {
            char delimiter = path[position++];
            int start = position;
            if (delimiter == '[')
            {
                while (position < path.Length && char.IsAsciiDigit(path[position]))
                {
                    position++;
                }

                if (position == path.Length || path[position++] != ']'
                    || !int.TryParse(path.AsSpan(start, position - start - 1), NumberStyles.None,
                        CultureInfo.InvariantCulture, out int index))
                {
                    return false;
                }

                pointer.Append("/I").Append(index.ToString(CultureInfo.InvariantCulture));
            }
            else if (delimiter == '.' && position < path.Length)
            {
                if (path[position] == '"')
                {
                    position++;
                    while (position < path.Length && path[position] != '"')
                    {
                        if (path[position++] == '\\')
                        {
                            position++;
                        }
                    }

                    if (position >= path.Length)
                    {
                        return false;
                    }

                    position++;
                    using JsonDocument name = JsonDocument.Parse(path.AsMemory(start, position - start));
                    AppendProperty(pointer, name.RootElement.GetString()!);
                }
                else
                {
                    while (position < path.Length && (char.IsLetterOrDigit(path[position]) || path[position] == '_'))
                    {
                        position++;
                    }

                    if (position == start)
                    {
                        return false;
                    }

                    AppendProperty(pointer, path[start..position]);
                }
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    private static void AppendProperty(StringBuilder pointer, string name)
    {
        // Keep object keys and array indices distinct, including a property named "0".
        pointer.Append("/P");
        OpenEdgeJsonScalar.AppendProperty(pointer, name);
    }
}
