#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Translates unsigned byte reads for properties configured with the OpenEdge SQL byte function.</summary>
internal static class OpenEdgeByteAccess
{
    internal static SqlExpression? Translate(Expression input, Expression? index, ExpressionVisitor visitor, ISqlExpressionFactory sql)
    {
        if (input.Type != typeof(byte[]) || visitor.Visit(input) is not ColumnExpression { Column: { } metadata } bytes
            || !string.Equals(bytes.TypeMapping?.StoreTypeNameBase, "varbinary", StringComparison.OrdinalIgnoreCase)
            || !metadata.PropertyMappings.Any(mapping => mapping.Property[OpenEdgeBinaryFunctions.ANNOTATION] is true))
        {
            return null;
        }

        SqlExpression? position = index == null ? sql.Constant(0) : visitor.Visit(index) as SqlExpression;
        if (position == null || position.Type != typeof(int))
        {
            return null;
        }

        string? owner = metadata.Table.Schema;
        return owner == null
            ? sql.Function(OpenEdgeBinaryFunctions.FUNCTION_NAME, [bytes, position], true, [true, true], typeof(byte))
            : sql.Function(owner, OpenEdgeBinaryFunctions.FUNCTION_NAME, [bytes, position], true, [true, true], typeof(byte));
    }
}
