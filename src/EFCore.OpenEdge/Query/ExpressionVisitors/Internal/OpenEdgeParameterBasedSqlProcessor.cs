#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;
using EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;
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
            if (processed is UpdateExpression or DeleteExpression)
            {
                processed = new OpenEdgeDmlPaging().Visit(processed);
            }

            processed = OpenEdgeScalarCorrelation.Rewrite(processed, base.Dependencies.SqlExpressionFactory);
            processed = OpenEdgeTopPerPartition.Rewrite(processed, base.Dependencies.SqlExpressionFactory,
                base.Dependencies.TypeMappingSource);
            processed = OpenEdgeOrdering.Rewrite(processed, base.Dependencies.SqlExpressionFactory);
            OpenEdgeSqlExpressionVisitor visitor = new OpenEdgeSqlExpressionVisitor(
                base.Dependencies.SqlExpressionFactory,
                base.Dependencies.TypeMappingSource,
                parametersDecorator,
                base.Parameters.UseRelationalNulls,
                processed is UpdateExpression or DeleteExpression);

            Expression query = visitor.Visit(processed);
            return visitor.Aliases?.Rewrite(query) ?? query;
        }

        private sealed class OpenEdgeSqlExpressionVisitor(
            ISqlExpressionFactory sql,
            IRelationalTypeMappingSource mappings,
            ParametersCacheDecorator parameters,
            bool useRelationalNulls,
            bool isWrite) : ExpressionVisitor
        {
            private bool _inProjection;
            private bool _inBitwise;
            private readonly OpenEdgeBitwiseExpressions _bits = new OpenEdgeBitwiseExpressions(sql);

            internal OpenEdgeProjectionAliases? Aliases { get; private set; }

            protected override Expression VisitExtension(Expression node)
            {
                // Expanded rows and scalar COALESCE wrappers introduce SELECT lists too.
                if (node is ProjectionExpression or ValuesExpression { RowValues: not null }
                    || node is SqlFunctionExpression functionToProject && OpenEdgeSearchCondition.RequiresScalarProjection(functionToProject))
                {
                    bool previous = this._inProjection;
                    this._inProjection = true;
                    Expression result = base.VisitExtension(node);
                    this._inProjection = previous;
                    if (node is ProjectionExpression original && result is ProjectionExpression projectedValue
                        && ProjectsLiftedBoolean(original.Expression))
                    {
                        return projectedValue.Update(this.AsCaseResult(projectedValue.Expression, preserveUnknown: true));
                    }

                    return result is SqlFunctionExpression { Arguments: { } inputs } projected && projected.Type == typeof(bool)
                        ? this.ProcessBooleanCoalesce(projected, inputs)
                        : result;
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
                    return sql.Constant(value, parameter.Type, sensitive: true, parameter.TypeMapping);
                }

                if (node is ShapedQueryExpression shapedQuery)
                {
                    Expression query = this.Visit(shapedQuery.QueryExpression);
                    return shapedQuery.Update(query, shapedQuery.ShaperExpression);
                }

                // At this point predicates, scalar expressions and projections have a
                // definite SQL context, including when nested in a navigation subquery.
                if (node is ExistsExpression existence
                    && OpenEdgeJsonArrayCount.Translate(existence, sql, mappings) is { } any)
                {
                    return this.Visit(any);
                }

                if (node is ScalarSubqueryExpression aggregate
                    && OpenEdgeJsonArrayCount.Translate(aggregate, sql, mappings) is { } count)
                {
                    return this.Visit(count);
                }

                if (node is ScalarSubqueryExpression inline
                    && OpenEdgeInlineCollectionScalar.Translate(inline, sql, this) is { } inlineResult)
                {
                    return this.Visit(inlineResult);
                }

                if (node is SqlBinaryExpression setComparison
                    && OpenEdgePrimitiveSetCount.Translate(setComparison, sql, this) is { } reduced)
                {
                    return this.Visit(reduced);
                }

                if (node is ScalarSubqueryExpression setAggregate
                    && OpenEdgePrimitiveSetCount.Translate(setAggregate, sql, this) is { } setCount)
                {
                    return this.Visit(setCount);
                }

                if (node is ScalarSubqueryExpression queryElement
                    && OpenEdgeJsonArrayElement.Translate(queryElement, sql) is { } element)
                {
                    return this.Visit(element);
                }

                if (node is SelectExpression collection)
                {
                    node = OpenEdgePrimitiveCollection.BindComparison(collection, sql, this.ReadParameter);
                }

                Expression visited = base.VisitExtension(node);
                if (isWrite && visited is UpdateExpression or ExistsExpression)
                {
                    visited = OpenEdgeExistenceJoin.Rewrite(visited, sql);
                }

                return visited switch
                {
                    SelectExpression select => this.ProcessSelect(select),
                    ExceptExpression difference => OpenEdgeExcept.Rewrite(difference, sql, mappings),
                    ScalarSubqueryExpression scalar => this.ProcessScalar(scalar),
                    SqlFunctionExpression { Name: Storage.OpenEdgeJsonUpdateFunctions.FUNCTION_NAME } patch when isWrite
                        => OpenEdgeJsonUpdate.Guard(patch, sql, mappings, this.ReadParameter),
                    JsonScalarExpression scalar => OpenEdgeJsonScalar.Translate(scalar, sql, mappings),
                    InExpression membership => this.ProcessMembership(membership),
                    ExistsExpression exists when exists.Subquery.Offset != null
                        || exists.Subquery.Tables is [SelectExpression { Tables.Count: 0 }, LeftJoinExpression]
                        => OpenEdgeBoundedSubquery.Rewrite(exists, sql, mappings),
                    SqlUnaryExpression { OperatorType: ExpressionType.Equal or ExpressionType.NotEqual, Operand: ScalarSubqueryExpression } comparison
                        => OpenEdgeBoundedSubquery.Rewrite(comparison, sql),
                    ExistsExpression { Subquery.GroupBy.Count: > 0 } exists => OpenEdgeGroupedExists.Rewrite(exists, sql, mappings),
                    ExistsExpression exists => OpenEdgeNullMembership.Rewrite(exists, sql),
                    UpdateExpression update => OpenEdgeUpdatePredicate.Rewrite(update, sql),
                    PredicateJoinExpressionBase join => join.Update(
                        join.Table, OpenEdgeOrderedScalar.RewriteJoin(this.AsPredicate(join.JoinPredicate), sql)),
                    SqlBinaryExpression binary => this.ProcessBinary(binary),
                    SqlUnaryExpression { OperatorType: ExpressionType.Convert } conversion
                        => OpenEdgeScalarConversion.Rewrite(conversion, sql, mappings),
                    SqlUnaryExpression { OperatorType: ExpressionType.Not } unary
                        when unary.Type == typeof(bool) => this.ProcessNegation(unary),
                    CaseExpression conditional => this.ProcessCase(conditional),
                    SqlFunctionExpression { IsBuiltIn: true, Name: "AVG" } average => OpenEdgeAverage.Rewrite(average, sql, mappings),
                    SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: { } arguments } function
                        when function.Type == typeof(bool) => this.ProcessBooleanCoalesce(function, arguments),
                    _ => visited
                };
            }

            private SqlExpression ProcessMembership(InExpression membership)
            {
                if (OpenEdgeOffsetText.IsMapped(membership.Item) && membership.Values is { } values)
                {
                    SqlExpression[] instants = new SqlExpression[values.Count];
                    for (int index = 0; index < values.Count; index++)
                    {
                        instants[index] = OpenEdgeOffsetText.Instant(values[index], sql);
                    }

                    return membership.Update(OpenEdgeOffsetText.Instant(membership.Item, sql), null, instants, null);
                }

                if (OpenEdgeSearchCondition.IsPredicate(membership.Item))
                {
                    // IN compares scalar values. UNKNOWN must remain NULL even when
                    // both true and false are present in the list.
                    SqlExpression item = this.AsCaseResult(membership.Item, preserveUnknown: true);
                    membership = membership.Update(item, membership.Subquery, membership.Values, membership.ValuesParameter);
                }

                if (membership.Item is CaseExpression
                    && OpenEdgeCaseMembership.Rewrite(membership, sql, this.ReadParameter) is { } predicate)
                {
                    return predicate;
                }

                return membership.Subquery == null
                    ? membership
                    : OpenEdgePagedApply.Rewrite(OpenEdgeNullMembership.UnwrapDistinct(membership), sql, mappings);
            }

            private SqlExpression ProcessScalar(ScalarSubqueryExpression scalar)
            {
                if (!this._inProjection || scalar.Subquery is not
                    {
                        Predicate: not null, GroupBy.Count: 0, Having: null, Offset: null, Limit: null,
                        Projection: [{ Expression: SqlFunctionExpression { IsBuiltIn: true } aggregate }]
                    })
                {
                    return OpenEdgeOrderedScalar.RewriteIndex(scalar, sql, mappings);
                }

                // OpenEdge may return no row for a correlated aggregate when the
                // parent is missing. A default inside the aggregate cannot run in
                // that case. Preserve only the count or EF's explicit SUM default.
                if (aggregate.Name == "COUNT")
                {
                    SqlExpression zero = scalar.Type == typeof(long)
                        ? sql.Constant(0L, scalar.TypeMapping)
                        : sql.Constant(0, scalar.TypeMapping);
                    return sql.Coalesce(scalar, zero);
                }

                return aggregate is { Name: "COALESCE",
                    Arguments: [SqlFunctionExpression { Name: "SUM", IsBuiltIn: true }, SqlConstantExpression fallback] }
                    ? sql.Coalesce(scalar, fallback)
                    : scalar;
            }

            private SelectExpression ProcessSelect(SelectExpression select)
            {
                select = OpenEdgeJsonGrouping.Rewrite(select, sql, mappings);
                select = OpenEdgeOrderedScalar.Rewrite(select, sql, mappings);
                select = OpenEdgeJsonOrdinals.Rewrite(select, sql);
                // The first pair of two ordered pages can be selected before
                // composing split queries only once the outer limit is known.
                if (select.Tables is [SelectExpression, CrossJoinExpression] && select.Limit is SqlParameterExpression)
                {
                    SqlExpression? pairLimit = this.InlinePageValue(select.Limit);
                    select = select.Update(select.Tables, select.Predicate, select.GroupBy, select.Having,
                        select.Projection, select.Orderings, select.Offset, pairLimit);
                }

                select = OpenEdgePagedApply.Rewrite(select, sql, mappings);
                select = OpenEdgeCorrelatedApply.Rewrite(select, sql);
                select = OpenEdgeUnionPredicate.Rewrite(select, sql);
                select = OpenEdgeUnionRank.Rewrite(select, sql, mappings);
                select = OpenEdgeNestedAggregate.Rewrite(select, sql);
                select = OpenEdgeDistinctAggregate.Rewrite(select, sql);
                select = OpenEdgeGroupedHaving.Rewrite(select);
                select = OpenEdgeGroupedProjection.Rewrite(select);
                select = OpenEdgeGroupedKey.Rewrite(select);
                select = OpenEdgeUnconditionalJoin.Rewrite(select, sql);
                foreach (ProjectionExpression projection in select.Projection)
                {
                    if (projection.Alias.Length > OpenEdgeIdentifier.MAX_LENGTH)
                    {
                        this.Aliases ??= new OpenEdgeProjectionAliases();
                        this.Aliases.Register(select);
                        break;
                    }
                }

                SqlExpression? offset = this.InlinePageValue(select.Offset);
                SqlExpression? limit = this.InlinePageValue(select.Limit);
                SqlExpression? predicate = select.Predicate == null ? null : this.AsFilter(select.Predicate);
                SqlExpression? having = select.Having == null ? null : this.AsPredicate(select.Having);

                if (offset is { } index && limit is SqlConstantExpression { Value: 1 }
                    && IsCollectionIndexLookup(select, index))
                {
                    // OpenEdge cannot correlate OFFSET. An unfiltered, zero-based collection
                    // has exactly one matching ordinal for each valid index.
                    SqlExpression lookup = sql.Equal(select.Orderings[0].Expression, index);
                    return select.Update(select.Tables, lookup, select.GroupBy, having, select.Projection, [], null, null);
                }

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

            private static bool IsCollectionIndexLookup(SelectExpression select, SqlExpression index)
            {
                if (select.IsDistinct || select.GroupBy.Count != 0 || select.Predicate != null || select.Having != null
                    || select.Tables is not [ValuesExpression { RowValues: { Count: > 0 } rows } values]
                    || values.ColumnNames.Count != 2 || !OpenEdgeInlineCollectionScalar.IsOuterIndex(index, values.Alias)
                    || select.Orderings is not [{ IsAscending: true, Expression: ColumnExpression order }]
                    || order.TableAlias != values.Alias || order.Name != values.ColumnNames[0]
                    || select.Projection is not [{ Expression: ColumnExpression item }]
                    || item.TableAlias != values.Alias || item.Name != values.ColumnNames[1])
                {
                    return false;
                }

                for (int position = 0; position < rows.Count; position++)
                {
                    if (rows[position].Values[0] is not SqlConstantExpression { Value: int ordinal } || ordinal != position)
                    {
                        return false;
                    }
                }

                return true;
            }

            private SqlExpression? InlinePageValue(SqlExpression? expression)
            {
                if (expression is SqlParameterExpression parameter)
                {
                    object value = this.ReadParameter(parameter) ?? 0;
                    return sql.Constant(value, parameter.TypeMapping);
                }

                // FETCH and OFFSET require literals. EF combines repeated Take calls using
                // LEAST, which may itself contain a previously combined row limit.
                if (expression is not SqlFunctionExpression
                    {
                        IsBuiltIn: true, Name: "LEAST" or "GREATEST", Arguments: { Count: > 0 } arguments
                    } bound || bound.Type != typeof(int))
                {
                    return expression;
                }

                bool minimum = bound.Name == "LEAST";
                int result = minimum ? int.MaxValue : int.MinValue;
                bool sensitive = false;
                foreach (SqlExpression argument in arguments)
                {
                    if (this.InlinePageValue(argument) is not SqlConstantExpression { Value: int number } literal)
                    {
                        return expression;
                    }

                    sensitive |= literal.IsSensitive || argument is SqlParameterExpression;
                    result = minimum ? Math.Min(result, number) : Math.Max(result, number);
                }

                return sql.Constant(result, sensitive, bound.TypeMapping);
            }

            private SqlExpression ProcessBinary(SqlBinaryExpression binary)
            {
                if (binary.Left.Type == typeof(DateTimeOffset) && binary.Right.Type == typeof(DateTimeOffset))
                {
                    return OpenEdgeScalarConversion.BindTimestamp(binary, sql);
                }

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

            private static bool ProjectsLiftedBoolean(SqlExpression expression)
            {
                // SQL NOT and logical AND/OR have the same three-valued truth table
                // as the lifted C# operators on bool?. A comparison such as flag == false
                // is different: its projected CLR result is never null.
                return expression.Type == typeof(bool) && expression switch
                {
                    SqlUnaryExpression { OperatorType: ExpressionType.Not, Operand: ColumnExpression { IsNullable: true } } => true,
                    SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse } binary =>
                        binary.Left is ColumnExpression { IsNullable: true } || binary.Right is ColumnExpression { IsNullable: true },
                    _ => false
                };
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

            private SqlExpression ProcessBooleanCoalesce(
                SqlFunctionExpression function, IReadOnlyList<SqlExpression> arguments)
            {
                if (arguments is [SqlExpression predicate, SqlConstantExpression { Value: false }]
                    && OpenEdgeSearchCondition.IsPredicate(predicate))
                {
                    if (predicate is InExpression membership && OpenEdgeNullMembership.Match(membership, sql) is { } exists)
                    {
                        return exists;
                    }

                    // CASE WHEN already falls back to false for both FALSE and UNKNOWN.
                    return this.AsCaseResult(predicate);
                }

                SqlExpression[]? values = null;
                for (int index = 0; index < arguments.Count; index++)
                {
                    if (OpenEdgeSearchCondition.IsPredicate(arguments[index]))
                    {
                        values ??= [.. arguments];
                        values[index] = this.AsCaseResult(arguments[index], preserveUnknown: true);
                    }
                }

                return values == null ? function : function.Update(null, values);
            }

            private CaseExpression ProcessCase(CaseExpression conditional)
            {
                SqlExpression? operand = conditional.Operand == null
                    ? null : this.AsCaseResult(conditional.Operand, preserveUnknown: true);
                CaseWhenClause[] cases = new CaseWhenClause[conditional.WhenClauses.Count];
                for (int i = 0; i < cases.Length; i++)
                {
                    CaseWhenClause clause = conditional.WhenClauses[i];
                    SqlExpression test = operand == null
                        ? this.AsPredicate(clause.Test) : this.AsCaseResult(clause.Test, preserveUnknown: true);
                    cases[i] = new CaseWhenClause(test, this.AsCaseResult(clause.Result, preserveUnknown: true));
                }

                SqlExpression? fallback = conditional.ElseResult == null
                    ? null : this.AsCaseResult(conditional.ElseResult, preserveUnknown: true);
                return conditional.Update(operand, cases, fallback);
            }

            private SqlExpression AsCaseResult(SqlExpression value, bool preserveUnknown = false)
            {
                // OpenEdge accepts predicates in WHEN, but THEN and ELSE require scalar values.
                // Keep a missing ELSE as NULL, independently of a false predicate.
                if (!OpenEdgeSearchCondition.IsPredicate(value))
                {
                    return value;
                }

                RelationalTypeMapping boolean = mappings.GetMapping(typeof(bool));
                SqlExpression whenTrue = sql.Constant(true, boolean);
                SqlExpression whenFalse = sql.Constant(false, boolean);
                if (preserveUnknown)
                {
                    // COALESCE must reach the fallback and a simple CASE must skip
                    // both Boolean arms when the comparison evaluates to UNKNOWN.
                    return new CaseExpression(
                        [new CaseWhenClause(value, whenTrue), new CaseWhenClause(sql.Not(value), whenFalse)], null);
                }

                return sql.Case([new CaseWhenClause(value, whenTrue)], whenFalse);
            }

            private SqlExpression AsFilter(SqlExpression expression)
            {
                // In a WHERE clause both false and unknown discard the row.
                // Conjoin the guard with the true arm to avoid evaluating a
                // correlated scalar query twice inside nested Boolean CASEs.
                if (expression is CaseExpression
                    {
                        Operand: null, ElseResult: SqlConstantExpression { Value: false },
                        WhenClauses: [{ Test: { } guard, Result: CaseExpression
                        {
                            Operand: null, ElseResult: null,
                            WhenClauses:
                            [
                                { Test: { } predicate, Result: SqlConstantExpression { Value: true } },
                                { Result: SqlConstantExpression { Value: false } }
                            ]
                        } }]
                    })
                {
                    return sql.AndAlso(guard, predicate);
                }

                return this.AsPredicate(expression);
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
                    if (useRelationalNulls)
                    {
                        return this.AsCaseResult(expression, preserveUnknown: true);
                    }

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
                // SQL that depends on a runtime value must bypass EF's command cache.
                return parameters.GetAndDisableCaching()[parameter.InvariantName];
            }
        }
    }
}
