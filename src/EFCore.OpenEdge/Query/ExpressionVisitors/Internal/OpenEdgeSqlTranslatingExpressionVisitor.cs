#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Translates operations that EF handles before dispatching method translators.</summary>
    internal sealed class OpenEdgeSqlTranslatingExpressionVisitor(
        RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
        QueryCompilationContext queryCompilationContext,
        QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
        : RelationalSqlTranslatingExpressionVisitor(
            dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
    {
        private readonly ISqlExpressionFactory _sql = dependencies.SqlExpressionFactory;
        private readonly OpenEdgeRowComparison _rows = new OpenEdgeRowComparison(queryCompilationContext, dependencies.SqlExpressionFactory);

        /// <inheritdoc />
        public override SqlExpression GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
            => this.Extremum("GREATEST", expressions, resultType);

        /// <inheritdoc />
        public override SqlExpression GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
            => this.Extremum("LEAST", expressions, resultType);

        protected override Expression VisitMethodCall(MethodCallExpression methodCallExpression)
        {
            if (OpenEdgeJsonPathExists.Translate(methodCallExpression, this, this._sql) is { } exists)
            {
                return exists;
            }

            if (OpenEdgeByteAccess.Translate(methodCallExpression, this, this._sql) is { } element)
            {
                return element;
            }

            if (OpenEdgePrimitiveCollection.Translate(methodCallExpression, this, this._sql) is { } collection)
            {
                return collection;
            }

            if (methodCallExpression.Method.DeclaringType == typeof(Enumerable)
                && methodCallExpression.Method.Name == nameof(Enumerable.Any)
                && methodCallExpression.Arguments is [Expression source]
                && source.Type == typeof(byte[])
                && this.Visit(source) is SqlExpression bytes)
            {
                SqlExpression length = this._sql.Function("LENGTH", [bytes], true, [true], typeof(int));
                SqlExpression zero = this._sql.Constant(0);
                return this._sql.GreaterThan(length, zero);
            }

            if (methodCallExpression.Method.DeclaringType == typeof(string)
                && methodCallExpression.Method.Name == nameof(string.Join)
                && methodCallExpression.Arguments is [Expression delimiter, NewArrayExpression { NodeType: ExpressionType.NewArrayInit } items]
                && items.Type == typeof(string[]) && delimiter.Type == typeof(string)
                && this.Visit(delimiter) is SqlExpression separator)
            {
                RelationalTypeMapping mapping = base.Dependencies.TypeMappingSource.GetMapping(typeof(string));
                SqlExpression empty = this._sql.Constant(string.Empty, mapping);
                separator = this._sql.Coalesce(separator, empty);
                SqlExpression? result = null;
                foreach (Expression item in items.Expressions)
                {
                    if (this.Visit(item) is not SqlExpression value)
                    {
                        return base.VisitMethodCall(methodCallExpression);
                    }

                    SqlExpression text = this._sql.Coalesce(value, empty);
                    if (result == null)
                    {
                        result = text;
                    }
                    else
                    {
                        result = Append(Append(result, separator), text);
                    }
                }

                return result ?? empty;

                SqlExpression Append(SqlExpression left, SqlExpression right)
                {
                    // Summing the declared capacities of bounded inputs would
                    // falsely infer a CLOB. Type the result without casting the SQL
                    // operands, and preserve the LOB guard on genuine LOB inputs.
                    RelationalTypeMapping? target = OpenEdgeLargeObject.IsLargeObject(left.TypeMapping) ? left.TypeMapping
                        : OpenEdgeLargeObject.IsLargeObject(right.TypeMapping) ? right.TypeMapping
                        : mapping;
                    return this._sql.Add(left, right, target);
                }
            }

            return base.VisitMethodCall(methodCallExpression);
        }

        protected override Expression VisitNew(NewExpression newExpression)
        {
            if (newExpression.Type == typeof(DateTimeOffset)
                && newExpression.Arguments.Count is 1 or 2
                && newExpression.Arguments[0].Type == typeof(DateTime)
                && this.Visit(newExpression.Arguments[0]) is SqlExpression timestamp)
            {
                OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(this._sql);
                if (newExpression.Arguments.Count == 1)
                {
                    SqlExpression text = this._sql.Convert(timestamp, typeof(string));
                    return this._sql.Function("TO_TIMESTAMP_TZ", [text], true, [true], typeof(DateTimeOffset));
                }

                if (this.Visit(newExpression.Arguments[1]) is SqlConstantExpression { Value: TimeSpan offset })
                {
                    return clock.AtOffset(timestamp, offset);
                }
            }

            return base.VisitNew(newExpression);
        }

        protected override Expression VisitBinary(BinaryExpression binaryExpression)
        {
            if (this._rows.Translate(binaryExpression, this) is { } comparison)
            {
                return comparison;
            }

            if (binaryExpression.NodeType == ExpressionType.ArrayIndex
                && OpenEdgeByteAccess.Translate(binaryExpression.Left, binaryExpression.Right, this, this._sql) is { } element)
            {
                return element;
            }

            if (binaryExpression.NodeType is ExpressionType.LeftShift or ExpressionType.RightShift
                && binaryExpression.Left.Type == typeof(int)
                && this.Visit(binaryExpression.Left) is SqlExpression operand
                && this.Visit(binaryExpression.Right) is SqlConstantExpression { Value: int shift })
            {
                SqlExpression factor = this._sql.Constant(1L << (shift & 31));
                if (binaryExpression.NodeType == ExpressionType.RightShift)
                {
                    SqlExpression number = this._sql.Convert(operand, typeof(double));
                    SqlExpression quotient = this._sql.Divide(number, factor);
                    return this._sql.Function("FLOOR", [quotient], true, [true], typeof(int));
                }

                SqlExpression wide = this._sql.Convert(operand, typeof(long));
                SqlExpression product = this._sql.Multiply(wide, factor);
                SqlExpression range = this._sql.Constant(1L << 32);
                SqlExpression remainder = this._sql.Modulo(product, range);
                SqlExpression maximum = this._sql.Constant((long)int.MaxValue);
                SqlExpression minimum = this._sql.Constant((long)int.MinValue);
                SqlExpression high = this._sql.GreaterThan(remainder, maximum);
                SqlExpression low = this._sql.LessThan(remainder, minimum);
                SqlExpression down = this._sql.Subtract(remainder, range);
                SqlExpression up = this._sql.Add(remainder, range);
                CaseWhenClause overflow = new CaseWhenClause(high, down);
                CaseWhenClause underflow = new CaseWhenClause(low, up);
                SqlExpression signed = this._sql.Case([overflow, underflow], remainder);
                return this._sql.Convert(signed, typeof(int));
            }

            Type leftType = Nullable.GetUnderlyingType(binaryExpression.Left.Type) ?? binaryExpression.Left.Type;
            if (binaryExpression.NodeType is ExpressionType.Add or ExpressionType.Subtract
                && (leftType == typeof(DateTime) || leftType == typeof(DateTimeOffset))
                && this.Visit(binaryExpression.Left) is SqlExpression timestamp
                && this.Visit(binaryExpression.Right) is SqlExpression other)
            {
                OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(this._sql);
                bool subtract = binaryExpression.NodeType == ExpressionType.Subtract;
                if (other.Type == typeof(TimeSpan))
                {
                    return clock.Shift(timestamp, other, subtract);
                }

                if (subtract && other.Type == leftType)
                {
                    return clock.Elapsed(other, timestamp);
                }
            }

            if (binaryExpression.NodeType == ExpressionType.Subtract
                && binaryExpression.Left.Type == typeof(TimeOnly)
                && binaryExpression.Right.Type == typeof(TimeOnly)
                && this.Visit(binaryExpression.Left) is SqlExpression end
                && this.Visit(binaryExpression.Right) is SqlExpression start)
            {
                if (OpenEdgeTimeTicks.IsClock(end) || OpenEdgeTimeTicks.IsClock(start))
                {
                    return new OpenEdgeTimeTicks(this._sql).Subtract(end, start);
                }

                OpenEdgeTimestampExpressions clock = new OpenEdgeTimestampExpressions(this._sql);
                SqlExpression milliseconds = clock.Difference("SQL_TSI_FRAC_SECOND", start, end);
                SqlExpression unit = this._sql.Fragment("SQL_TSI_FRAC_SECOND");
                SqlExpression midnight = this._sql.Fragment("{t '00:00:00'}");
                SqlExpression wrapped = this._sql.Function(
                    "TIMESTAMPADD", [unit, milliseconds, midnight], true, [false, true, false], typeof(DateTime));
                return this._sql.Convert(wrapped, typeof(TimeSpan));
            }

            Expression translated = base.VisitBinary(binaryExpression);
            if (leftType == typeof(TimeOnly)
                && translated is SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal or ExpressionType.NotEqual
                        or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
                        or ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                } clockComparison
                && OpenEdgeTimeTicks.IsClock(clockComparison.Left) != OpenEdgeTimeTicks.IsClock(clockComparison.Right))
            {
                OpenEdgeTimeTicks ticks = new OpenEdgeTimeTicks(this._sql);
                SqlExpression leftClock = this._sql.ApplyDefaultTypeMapping(ticks.Read(clockComparison.Left));
                SqlExpression rightClock = this._sql.ApplyDefaultTypeMapping(ticks.Read(clockComparison.Right));
                return clockComparison.Update(leftClock, rightClock);
            }

            return binaryExpression.NodeType is ExpressionType.AndAlso or ExpressionType.OrElse
                ? OpenEdgeByteAccess.ApplyLengthGuard(translated, this._sql)
                : translated;
        }

        protected override Expression VisitUnary(UnaryExpression unaryExpression)
        {
            if (unaryExpression.NodeType == ExpressionType.ArrayLength
                && unaryExpression.Operand.Type == typeof(byte[])
                && this.Visit(unaryExpression.Operand) is SqlExpression bytes)
            {
                return this._sql.Function("LENGTH", [bytes], true, [true], typeof(int));
            }

            return base.VisitUnary(unaryExpression);
        }

        private SqlExpression Extremum(string name, IReadOnlyList<SqlExpression> expressions, Type resultType)
        {
            // EF can place a combined Take directly in a row limit, without a surrounding
            // expression to infer its mapping. Preserve any mapping supplied by a column.
            RelationalTypeMapping? mapping = ExpressionExtensions.InferTypeMapping(expressions);
            IEnumerable<bool> nullability = Enumerable.Repeat(true, expressions.Count);
            SqlExpression function = this._sql.Function(name, expressions, true, nullability, resultType, mapping);
            return this._sql.ApplyDefaultTypeMapping(function);
        }
    }
}
