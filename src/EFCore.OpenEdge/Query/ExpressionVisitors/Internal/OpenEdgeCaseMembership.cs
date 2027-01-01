#nullable enable

using System;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Tests membership of an integer chosen by a two-valued existence predicate.</summary>
internal static class OpenEdgeCaseMembership
{
    internal static SqlExpression? Rewrite(InExpression membership, ISqlExpressionFactory sql,
        Func<SqlParameterExpression, object?> readParameter)
    {
        if (membership is not
            {
                Values: { Count: > 0 } values,
                Item: CaseExpression
                {
                    Operand: null, TypeMapping.Converter: null,
                    WhenClauses: [{ Test: { } test, Result: SqlConstantExpression
                        { Value: int whenTrue, TypeMapping.Converter: null } }],
                    ElseResult: SqlConstantExpression { Value: int whenFalse, TypeMapping.Converter: null }
                }
            }
            || test is not (ExistsExpression or SqlUnaryExpression
                { OperatorType: ExpressionType.Not, Operand: ExistsExpression }))
        {
            return null;
        }

        // A scalar CASE around a correlated EXISTS introduces another scope
        // that OpenEdge cannot resolve. Determine which branches are accepted
        // and leave the existence check in its original scope instead.
        bool acceptsTrue = false;
        bool acceptsFalse = false;
        foreach (SqlExpression value in values)
        {
            if (value.Type != typeof(int) || value.TypeMapping?.Converter != null)
            {
                return null;
            }

            object? candidate = value switch
            {
                SqlConstantExpression constant => constant.Value,
                SqlParameterExpression parameter => readParameter(parameter),
                _ => null
            };

            if (candidate is not int number)
            {
                // A SQL null in the list can make IN unknown on a miss.
                return null;
            }

            acceptsTrue |= number == whenTrue;
            acceptsFalse |= number == whenFalse;
        }

        if (acceptsTrue == acceptsFalse)
        {
            return sql.Equal(sql.Constant(1), sql.Constant(acceptsTrue ? 1 : 0));
        }

        return acceptsTrue ? test : sql.Not(test);
    }
}
