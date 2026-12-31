#nullable enable

using System;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>
    /// Applies OpenEdge SQL rules after EF has expanded parameters and processed nullability.
    /// </summary>
    public class OpenEdgeParameterBasedSqlProcessor : RelationalParameterBasedSqlProcessor
    {
        /// <inheritdoc />
        public OpenEdgeParameterBasedSqlProcessor(
            RelationalParameterBasedSqlProcessorDependencies dependencies,
            RelationalParameterBasedSqlProcessorParameters parameters)
            : base(dependencies, parameters)
        {
        }

        /// <inheritdoc />
        public override Expression Process(Expression queryExpression, ParametersCacheDecorator parametersDecorator)
        {
            Expression processed = base.Process(queryExpression, parametersDecorator);
            OpenEdgeSqlExpressionVisitor visitor = new OpenEdgeSqlExpressionVisitor(
                base.Dependencies.SqlExpressionFactory,
                base.Dependencies.TypeMappingSource,
                parametersDecorator);

            return visitor.Visit(processed);
        }

        private sealed class OpenEdgeSqlExpressionVisitor(
            ISqlExpressionFactory sql,
            IRelationalTypeMappingSource mappings,
            ParametersCacheDecorator parameters) : ExpressionVisitor
        {
            private bool _inProjection;
            private bool _inBitwise;
            private readonly OpenEdgeBitwiseExpressions _bits = new OpenEdgeBitwiseExpressions(sql);

            protected override Expression VisitExtension(Expression node)
            {
                if (node is ProjectionExpression projection)
                {
                    bool previous = this._inProjection;
                    this._inProjection = true;
                    Expression result = base.VisitExtension(projection);
                    this._inProjection = previous;
                    return result;
                }

                if (node is SqlBinaryExpression binaryMask && OpenEdgeBitwiseExpressions.IsBitwise(binaryMask)
                    && !this._inBitwise)
                {
                    this._inBitwise = true;
                    SqlBinaryExpression mask = (SqlBinaryExpression)base.VisitExtension(binaryMask);
                    this._inBitwise = false;
                    SqlExpression expanded = this._bits.Translate(mask);
                    return this.Visit(expanded);
                }

                if (node is SqlUnaryExpression { OperatorType: ExpressionType.Not } complement
                    && complement.Type != typeof(bool))
                {
                    SqlExpression operand = (SqlExpression)this.Visit(complement.Operand);
                    object minusOne = Convert.ChangeType(-1, complement.Type);
                    SqlExpression mask = sql.Constant(minusOne, complement.Type, complement.TypeMapping);
                    return sql.Subtract(mask, operand);
                }

                if (node is SqlFunctionExpression { IsBuiltIn: true, Name: "LOCATE", Arguments.Count: 3 } locate)
                {
                    // OpenEdge accepts bound search text but requires a literal start offset.
                    bool previous = this._inProjection;
                    this._inProjection = true;
                    SqlExpression offset = (SqlExpression)this.Visit(locate.Arguments[2]);
                    this._inProjection = previous;
                    node = locate.Update(null, [locate.Arguments[0], locate.Arguments[1], offset]);
                }

                if (node is SqlParameterExpression bytes && bytes.Type == typeof(byte[])
                    && this.ReadParameter(bytes) is byte[] { Length: 0 } empty)
                {
                    // The wire driver binds an empty binary parameter as the byte 0x00.
                    return sql.Constant(empty, bytes.Type, bytes.TypeMapping);
                }

                if ((this._inProjection || this._inBitwise) && node is SqlParameterExpression parameter)
                {
                    // OpenEdge rejects placeholders even inside CAST and CASE in the
                    // SELECT list. Let EF's type mapping format and escape the literal.
                    object? value = this.ReadParameter(parameter);
                    return sql.Constant(value, parameter.Type, parameter.TypeMapping);
                }

                if (node is ShapedQueryExpression shapedQuery)
                {
                    Expression query = this.Visit(shapedQuery.QueryExpression);
                    return shapedQuery.Update(query, shapedQuery.ShaperExpression);
                }

                // At this point predicates, scalar expressions and projections have a
                // definite SQL context, including when nested in a navigation subquery.
                Expression visited = base.VisitExtension(node);
                return visited switch
                {
                    SelectExpression select => this.ProcessSelect(select),
                    SqlBinaryExpression binary => this.ProcessBinary(binary),
                    SqlUnaryExpression { OperatorType: ExpressionType.Not } unary
                        when unary.Type == typeof(bool) => this.ProcessNegation(unary),
                    CaseExpression { Operand: null } conditional => this.ProcessCase(conditional),
                    _ => visited
                };
            }

            private SelectExpression ProcessSelect(SelectExpression select)
            {
                SqlExpression? offset = this.InlinePageValue(select.Offset);
                SqlExpression? limit = this.InlinePageValue(select.Limit);
                SqlExpression? predicate = select.Predicate == null ? null : this.AsPredicate(select.Predicate);
                SqlExpression? having = select.Having == null ? null : this.AsPredicate(select.Having);

                return select.Update(
                    select.Tables,
                    predicate,
                    select.GroupBy,
                    having,
                    select.Projection,
                    select.Orderings,
                    offset,
                    limit);
            }

            private SqlExpression? InlinePageValue(SqlExpression? expression)
            {
                if (expression is not SqlParameterExpression parameter)
                {
                    return expression;
                }

                object value = this.ReadParameter(parameter) ?? 0;
                return sql.Constant(value, parameter.TypeMapping);
            }

            private SqlExpression ProcessBinary(SqlBinaryExpression binary)
            {
                if (binary.OperatorType is ExpressionType.AndAlso or ExpressionType.OrElse)
                {
                    SqlExpression left = this.AsPredicate(binary.Left);
                    SqlExpression right = this.AsPredicate(binary.Right);
                    return binary.Update(left, right);
                }

                if (binary.OperatorType is not (ExpressionType.Equal or ExpressionType.NotEqual)
                    || binary.Left.Type != typeof(bool) || binary.Right.Type != typeof(bool))
                {
                    return binary;
                }

                SqlExpression leftValue = this.AsBitValue(binary.Left);
                SqlExpression rightValue = this.AsBitValue(binary.Right);
                return binary.Update(leftValue, rightValue);
            }

            private SqlExpression ProcessNegation(SqlUnaryExpression unary)
            {
                if (OpenEdgeSearchCondition.IsPredicate(unary.Operand))
                {
                    return unary;
                }

                SqlExpression zero = this.BooleanLiteral(unary.Operand, false);
                return sql.Equal(unary.Operand, zero);
            }

            private CaseExpression ProcessCase(CaseExpression conditional)
            {
                CaseWhenClause[] cases = new CaseWhenClause[conditional.WhenClauses.Count];
                for (int i = 0; i < cases.Length; i++)
                {
                    CaseWhenClause clause = conditional.WhenClauses[i];
                    SqlExpression test = this.AsPredicate(clause.Test);
                    cases[i] = new CaseWhenClause(test, clause.Result);
                }

                return conditional.Update(null, cases, conditional.ElseResult);
            }

            private SqlExpression AsPredicate(SqlExpression expression)
            {
                if (OpenEdgeSearchCondition.IsPredicate(expression))
                {
                    return expression;
                }

                SqlExpression one = this.BooleanLiteral(expression, true);
                return sql.Equal(expression, one);
            }

            private SqlExpression AsBitValue(SqlExpression expression)
            {
                if (OpenEdgeSearchCondition.IsPredicate(expression))
                {
                    SqlExpression one = this.IntegerLiteral(true);
                    SqlExpression zero = this.IntegerLiteral(false);
                    CaseWhenClause clause = new CaseWhenClause(expression, one);
                    return sql.Case([clause], zero);
                }

                if (expression.TypeMapping?.Converter != null)
                {
                    // A bool converter owns its literals and parameter values (e.g. "Y"/"N").
                    return expression;
                }

                object? value = expression switch
                {
                    SqlParameterExpression parameter => this.ReadParameter(parameter),
                    SqlConstantExpression constant => constant.Value,
                    _ => null
                };

                return value is bool boolean ? this.IntegerLiteral(boolean) : expression;
            }

            private SqlExpression BooleanLiteral(SqlExpression operand, bool value)
            {
                RelationalTypeMapping? mapping = operand.TypeMapping;
                return mapping?.Converter == null
                    ? this.IntegerLiteral(value)
                    : sql.Constant(value, typeof(bool), mapping);
            }

            private SqlExpression IntegerLiteral(bool value)
            {
                RelationalTypeMapping mapping = mappings.GetMapping(typeof(int));
                return sql.Constant(value ? 1 : 0, mapping);
            }

            private object? ReadParameter(SqlParameterExpression parameter)
            {
                // Only SQL that embeds a runtime value must bypass EF's command cache.
                return parameters.GetAndDisableCaching()[parameter.InvariantName];
            }
        }
    }
}
