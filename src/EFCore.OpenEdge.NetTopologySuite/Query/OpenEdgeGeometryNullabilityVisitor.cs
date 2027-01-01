using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using NetTopologySuite.Geometries;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Query;

/// <summary>Preserves a null geometry as a null result when the projection can represent it.</summary>
internal sealed class OpenEdgeGeometryNullabilityVisitor : ExpressionVisitor
{
    private static readonly MethodInfo ReferenceEqualsMethod =
        typeof(object).GetMethod(nameof(object.ReferenceEquals), [typeof(object), typeof(object)])!;
    private static readonly OpenEdgeGeometryNullabilityVisitor Projection = new OpenEdgeGeometryNullabilityVisitor(true);
    private readonly bool _inProjection;

    private OpenEdgeGeometryNullabilityVisitor(bool inProjection)
        => this._inProjection = inProjection;

    internal static OpenEdgeGeometryNullabilityVisitor Query { get; } = new OpenEdgeGeometryNullabilityVisitor(false);

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (node.Method.DeclaringType == typeof(Queryable))
        {
            if (node.Method.Name == nameof(Queryable.Select))
            {
                Expression source = Query.Visit(node.Arguments[0]);
                Expression selector = Projection.Visit(node.Arguments[1]);
                return node.Update(null, [source, selector]);
            }

            // Predicates, orderings and grouping keys must still translate to SQL.
            return this._inProjection ? Query.Visit(node) : base.VisitMethodCall(node);
        }

        if (this._inProjection && !node.Type.IsValueType && IsGeometryType(node.Method.DeclaringType))
        {
            Expression? missing = GetMissingInput(node, client: true);
            if (IsGeometryType(node.Type) && node.Arguments is [MethodCallExpression index]
                && LiftIndexAggregate(index) is Expression nullableIndex)
            {
                // An empty aggregate produces SQL NULL. Do not unwrap that index before
                // the projection has established that there is a geometry to read.
                MemberExpression hasIndex = Expression.Property(nullableIndex, nameof(Nullable<int>.HasValue));
                UnaryExpression absent = Expression.Not(hasIndex);
                missing = missing == null ? absent : Expression.OrElse(missing, absent);
                MemberExpression value = Expression.Property(nullableIndex, nameof(Nullable<int>.Value));
                node = node.Update(node.Object, [value]);
            }

            if (missing != null)
            {
                return Guard(node, missing);
            }
        }

        return base.VisitMethodCall(node);
    }

    protected override Expression VisitConditional(ConditionalExpression node)
    {
        ConditionalExpression result = (ConditionalExpression)base.VisitConditional(node);
        if (!this._inProjection || !IsGeometryType(result.Type) || result.Test is not BinaryExpression comparison
            || comparison.NodeType is not (ExpressionType.Equal or ExpressionType.NotEqual or ExpressionType.GreaterThan
                or ExpressionType.GreaterThanOrEqual or ExpressionType.LessThan or ExpressionType.LessThanOrEqual))
        {
            return result;
        }

        // A comparison on an absent geometry (e.g. a missing polygon's ring count)
        // cannot satisfy CASE WHEN. Leave evaluation of the selected branch to EF.
        Expression? left = GetMissingInput(comparison.Left, client: true);
        Expression? right = GetMissingInput(comparison.Right, client: true);
        Expression? missing = left != null && right != null ? Expression.OrElse(left, right) : left ?? right;
        if (missing == null)
        {
            return result;
        }

        UnaryExpression present = Expression.Not(missing);
        BinaryExpression condition = Expression.AndAlso(present, comparison);
        return result.Update(condition, result.IfTrue, result.IfFalse);
    }

    protected override Expression VisitUnary(UnaryExpression node)
    {
        // Keep a non-nullable result's normal failure behavior. Lift only when the
        // selector itself requests a nullable value, e.g. (double?)point.Distance(other).
        if (this._inProjection && IsNullableLift(node) && GetMissingInput(node.Operand, client: true) is Expression missing)
        {
            return Guard(node, missing);
        }

        return base.VisitUnary(node);
    }

    protected override Expression VisitBinary(BinaryExpression node)
    {
        if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            Expression? candidate = node.Right is ConstantExpression { Value: null } ? node.Left
                : node.Left is ConstantExpression { Value: null } ? node.Right : null;

            // A lifted, strict spatial operation returns null exactly when one of its
            // geometry inputs is null. Testing that fact needs no server spatial function.
            if (candidate is UnaryExpression lift && IsNullableLift(lift)
                && GetMissingInput(lift.Operand, client: false) is Expression missing)
            {
                return node.NodeType == ExpressionType.Equal ? missing : Expression.Not(missing);
            }
        }

        return base.VisitBinary(node);
    }

    private static bool IsNullableLift(UnaryExpression expression)
        => expression.NodeType == ExpressionType.Convert && expression.Method == null
            && Nullable.GetUnderlyingType(expression.Type) == expression.Operand.Type;

    private static MethodCallExpression? LiftIndexAggregate(MethodCallExpression index)
    {
        if (index.Type != typeof(int) || index.Method.DeclaringType != typeof(Queryable)
            || index.Method.Name is not (nameof(Queryable.Min) or nameof(Queryable.Max))
            || index.Arguments is not [Expression source, UnaryExpression { Operand: LambdaExpression selector }])
        {
            return null;
        }

        // Keep MIN/MAX as a scalar SQL subquery. Only its result becomes nullable.
        UnaryExpression body = Expression.Convert(selector.Body, typeof(int?));
        LambdaExpression lifted = Expression.Lambda(body, selector.Parameters);
        UnaryExpression quoted = Expression.Quote(lifted);
        Type sourceType = selector.Parameters[0].Type;
        MethodInfo definition = index.Method.GetGenericMethodDefinition();
        MethodInfo aggregate = definition.MakeGenericMethod(sourceType, typeof(int?));
        return Expression.Call(aggregate, source, quoted);
    }

    private static Expression Guard(Expression result, Expression missing)
    {
        ConstantExpression absent = Expression.Constant(null, result.Type);
        return Expression.Condition(missing, absent, result);
    }

    private static Expression? GetMissingInput(Expression operation, bool client)
    {
        switch (operation)
        {
            case MemberExpression { Expression: { } instance } member when IsGeometryType(member.Member.DeclaringType):
                return IsMissing(instance, client);
            case MethodCallExpression { Object: { } receiver } call
                when IsGeometryType(call.Method.DeclaringType) && call.Method.Name != nameof(object.Equals)
                    && call.Method.GetBaseDefinition().DeclaringType != typeof(object):
                Expression? missing = IsMissing(receiver, client);
                foreach (Expression argument in call.Arguments)
                {
                    if (IsGeometryType(argument.Type) && IsMissing(argument, client) is Expression absent)
                    {
                        missing = missing == null ? absent : Expression.OrElse(missing, absent);
                    }
                }

                return missing;
            default:
                return null;
        }
    }

    private static bool IsGeometryType(Type? type)
        => type?.Assembly == typeof(Geometry).Assembly && typeof(Geometry).IsAssignableFrom(type);

    private static Expression? IsMissing(Expression geometry, bool client)
    {
        if (geometry is ConstantExpression { Value: not null } or NewExpression or MemberInitExpression)
        {
            return null;
        }

        ConstantExpression absent = Expression.Constant(null, geometry.Type);
        // Check projected values after materialization. OpenEdge restricts BLOBs in SQL CASE expressions.
        return client
            ? Expression.Call(ReferenceEqualsMethod, geometry, absent)
            : Expression.ReferenceEqual(geometry, absent);
    }
}
