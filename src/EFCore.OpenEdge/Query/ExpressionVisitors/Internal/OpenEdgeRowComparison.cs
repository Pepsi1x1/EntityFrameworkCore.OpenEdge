#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Compares constructed row keys component by component, retaining EF's scalar null semantics.</summary>
internal sealed class OpenEdgeRowComparison(QueryCompilationContext context, ISqlExpressionFactory sql)
{
    internal SqlExpression? Translate(BinaryExpression comparison, ExpressionVisitor visitor)
    {
        if (comparison.NodeType is not (ExpressionType.Equal or ExpressionType.NotEqual)
            || comparison.Method != null || comparison.Left.Type != comparison.Right.Type)
        {
            return null;
        }

        Type type = comparison.Left.Type;
        if (!type.IsClass || !type.IsGenericType)
        {
            return null;
        }

        bool tuple = type.Assembly == typeof(Tuple).Assembly && typeof(ITuple).IsAssignableFrom(type);
        if (!tuple && !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
        {
            return null;
        }

        Expression key = comparison.Left;
        Expression other = comparison.Right;
        if (key is QueryParameterExpression or ConstantExpression)
        {
            (key, other) = (other, key);
        }

        IReadOnlyList<Expression>? left = Components(key, tuple);
        if (left == null)
        {
            return null;
        }

        bool equal = comparison.NodeType == ExpressionType.Equal;
        SqlExpression? result = null;
        IReadOnlyList<Expression>? right;
        if (other is QueryParameterExpression parameter)
        {
            right = this.Extract(parameter, key, left.Count, out QueryParameterExpression present);
            if (visitor.Visit(present) is not SqlExpression exists)
            {
                return null;
            }

            result = sql.Equal(exists, sql.Constant(equal));
        }
        else
        {
            right = Components(other, tuple);
        }

        if (right == null || left.Count == 0 || left.Count != right.Count)
        {
            return null;
        }

        // A constructed anonymous key can be matched against supplied scalar
        // values. Two row-dependent object constructions use CLR reference
        // identity rather than key equality, so leave them to EF.
        if (!tuple && other is NewExpression && !IsSupplied(left) && !IsSupplied(right))
        {
            return null;
        }

        for (int index = 0; index < left.Count; index++)
        {
            if (left[index].Type != right[index].Type
                || visitor.Visit(left[index]) is not SqlExpression first
                || visitor.Visit(right[index]) is not SqlExpression second)
            {
                return null;
            }

            SqlExpression component = equal ? sql.Equal(first, second) : sql.NotEqual(first, second);
            result = result == null ? component : equal ? sql.AndAlso(result, component) : sql.OrElse(result, component);
        }

        return result;
    }

    private static bool IsSupplied(IReadOnlyList<Expression> values)
        => values.All(value => value is ConstantExpression or QueryParameterExpression);

    private Expression[] Extract(QueryParameterExpression parameter, Expression key, int count,
        out QueryParameterExpression present)
    {
        // EF parameterizes a captured row as one object. Extract the values
        // on every execution so a cached query never reuses a previous key.
        ParameterExpression query = QueryCompilationContext.QueryContextParameter;
        MemberExpression parameters = Expression.Property(query, nameof(QueryContext.Parameters));
        ConstantExpression name = Expression.Constant(parameter.Name);
        IndexExpression entry = Expression.Property(parameters, "Item", name);
        UnaryExpression row = Expression.Convert(entry, parameter.Type);
        BinaryExpression hasValue = Expression.ReferenceNotEqual(row, Expression.Constant(null, parameter.Type));
        string prefix = "oe_row_" + parameter.Name + "_";
        present = context.RegisterRuntimeParameter(prefix + "present", Expression.Lambda(hasValue, query));

        Expression[] values = new Expression[count];
        for (int index = 0; index < count; index++)
        {
            MemberExpression member = key is NewExpression { Members: { } properties }
                ? Expression.MakeMemberAccess(row, properties[index])
                : Expression.Property(row, index == 7 ? "Rest" : $"Item{index + 1}");
            if (index == 7 && key is MethodCallExpression)
            {
                member = Expression.Property(member, "Item1");
            }

            ConditionalExpression value = Expression.Condition(hasValue, member, Expression.Default(member.Type));
            values[index] = context.RegisterRuntimeParameter(prefix + index, Expression.Lambda(value, query));
        }

        return values;
    }

    private static IReadOnlyList<Expression>? Components(Expression value, bool tuple)
    {
        if (!tuple)
        {
            return value is NewExpression { Members: not null } anonymous ? anonymous.Arguments : null;
        }

        // Tuple.Create with eight arguments wraps the final value in a nested
        // tuple. Do not confuse its flat ITuple index with a constructor's Rest.
        if (value is NewExpression constructor)
        {
            return constructor.Arguments;
        }

        if (value is MethodCallExpression { Method.Name: nameof(Tuple.Create) } factory
            && factory.Method.DeclaringType == typeof(Tuple))
        {
            return factory.Arguments;
        }

        // EF folds a constant Tuple.Create call before SQL translation.
        if (value is not ConstantExpression { Value: ITuple row } || row.Length > 8)
        {
            return null;
        }

        Type[] types = value.Type.GetGenericArguments();
        if (types.Length != row.Length)
        {
            return null;
        }

        if (types.Length == 8)
        {
            types[7] = types[7].GetGenericArguments()[0];
        }

        Expression[] constants = new Expression[types.Length];
        for (int index = 0; index < constants.Length; index++)
        {
            object? item = row[index];
            Type underlying = Nullable.GetUnderlyingType(types[index]) ?? types[index];
            ConstantExpression literal = Expression.Constant(item, item == null ? types[index] : underlying);
            constants[index] = literal.Type == types[index] ? literal : Expression.Convert(literal, types[index]);
        }

        return constants;
    }
}
