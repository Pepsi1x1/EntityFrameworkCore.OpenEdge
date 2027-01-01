#nullable enable

using System;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using EntityFrameworkCore.OpenEdge.Extensions;
using EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;
using EntityFrameworkCore.OpenEdge.Storage.Internal;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using EntityFrameworkCore.OpenEdge.Update.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.Sql.Internal
{
    /// <summary>
    /// Renders EF's relational expressions using OpenEdge SQL and positional ODBC bindings.
    /// </summary>
    public class OpenEdgeSqlGenerator : QuerySqlGenerator
    {
        private const string SINGLE_ROW_SOURCE = " FROM SYSPROGRESS.SYSCALCTABLE";
        private readonly IRelationalTypeMappingSource _typeMappingSource;
        private SelectExpression? _projectionSource;
        private bool _insideCase;
        private TableExpression? _writeTarget;
        private string? _captureKey;

        /// <inheritdoc />
        public OpenEdgeSqlGenerator(
            QuerySqlGeneratorDependencies dependencies,
            IRelationalTypeMappingSource typeMappingSource)
            : base(dependencies)
        {
            this._typeMappingSource = typeMappingSource;
        }

        /// <inheritdoc />
        public override IRelationalCommand GetCommand(Expression queryExpression)
        {
            IRelationalCommand command = base.GetCommand(queryExpression);
            if (queryExpression is not DeleteExpression { Table.Table: ITable table }
                || OpenEdgeBulkDelete.GetKey(table) is not IColumn key)
            {
                return command;
            }

            if (command is not OpenEdgeRelationalCommand target)
            {
                throw new NotSupportedException("OpenEdge bulk delete cascades require the OpenEdge relational command builder.");
            }

            // EF has validated the DELETE shape. Revisit the same expression to retain
            // tags, parameter order and redaction in the key query.
            try
            {
                this._captureKey = base.Dependencies.SqlGenerationHelper.DelimitIdentifier(key.Name);
                IRelationalCommand capture = base.GetCommand(queryExpression);
                target.BulkDelete = new OpenEdgeBulkDelete(table, this._captureKey, capture,
                    base.Dependencies.SqlGenerationHelper, base.Dependencies.RelationalCommandBuilderFactory,
                    this._typeMappingSource.GetMapping(typeof(int)));
                return target;
            }
            finally
            {
                this._captureKey = null;
            }
        }

        protected override Expression VisitDelete(DeleteExpression deleteExpression)
        {
            this._writeTarget = deleteExpression.Table;
            try
            {
                if (this._captureKey == null)
                {
                    return base.VisitDelete(deleteExpression);
                }

                base.Sql.Append("SELECT ").Append(this._captureKey).Append(" FROM ");
                this.Visit(deleteExpression.Table);
                if (deleteExpression.SelectExpression.Predicate is { } predicate)
                {
                    base.Sql.AppendLine().Append("WHERE ");
                    this.Visit(predicate);
                }

                return deleteExpression;
            }
            finally
            {
                this._writeTarget = null;
            }
        }

        protected override Expression VisitUpdate(UpdateExpression updateExpression)
        {
            this._writeTarget = updateExpression.Table;
            try
            {
                SelectExpression target = updateExpression.SelectExpression;
                bool explicitAllRows = OpenEdgeUpdatePredicate.RequiresAllRowsPredicate(updateExpression);
                if (target is not { Tables: [TableExpression table], Offset: null, Limit: null, Having: null,
                        GroupBy.Count: 0, Projection.Count: 0, Orderings.Count: 0, IsDistinct: false }
                    || table != updateExpression.Table
                    || !explicitAllRows && !updateExpression.ColumnValueSetters.Any(setter => setter.Value is ScalarSubqueryExpression))
                {
                    return base.VisitUpdate(updateExpression);
                }

                base.Sql.Append("UPDATE ");
                this.Visit(table);
                base.Sql.AppendLine().Append("SET ");
                for (int index = 0; index < updateExpression.ColumnValueSetters.Count; index++)
                {
                    if (index != 0)
                    {
                        base.Sql.AppendLine(",");
                    }

                    ColumnValueSetter setter = updateExpression.ColumnValueSetters[index];
                    string column = base.Dependencies.SqlGenerationHelper.DelimitIdentifier(setter.Column.Name);
                    // OpenEdge requires the row-assignment syntax even when a
                    // query projects only one value into a single target column.
                    string destination = setter.Value is ScalarSubqueryExpression ? $"({column})" : column;
                    base.Sql.Append(destination).Append(" = ");
                    this.Visit(setter.Value);
                }

                if (target.Predicate != null)
                {
                    base.Sql.AppendLine().Append("WHERE ");
                    this.Visit(target.Predicate);
                }
                else if (explicitAllRows)
                {
                    base.Sql.AppendLine().Append("WHERE 1 = 1");
                }

                return updateExpression;
            }
            finally
            {
                this._writeTarget = null;
            }
        }

        /// <inheritdoc />
        protected override bool RequiresParentheses(SqlExpression outerExpression, SqlExpression innerExpression)
            // Projection parameters are inlined after translation. A negated literal
            // can therefore start with two minus signs, opening a SQL line comment.
            => outerExpression is SqlUnaryExpression { OperatorType: ExpressionType.Negate }
                && innerExpression is SqlConstantExpression
                || base.RequiresParentheses(outerExpression, innerExpression);

        protected override Expression VisitTable(TableExpression tableExpression)
        {
            // OpenEdge accepts table aliases in SELECT, but rejects them on a DML target.
            if (tableExpression != this._writeTarget)
            {
                return base.VisitTable(tableExpression);
            }

            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            string name = helper.DelimitIdentifier(tableExpression.Name, tableExpression.Schema);
            base.Sql.Append(name);
            return tableExpression;
        }

        protected override Expression VisitTableValuedFunction(TableValuedFunctionExpression function)
        {
            if (function.IsBuiltIn || function.Arguments.Count != 0)
            {
                return base.VisitTableValuedFunction(function);
            }

            // A parameterless table function is a named relation in OpenEdge.
            // Keep its mapped schema and alias when reading the backing view.
            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            string view = helper.DelimitIdentifier(function.Name, function.Schema);
            string alias = helper.DelimitIdentifier(function.Alias);
            base.Sql.Append(view).Append(base.AliasSeparator).Append(alias);
            return function;
        }

        protected override Expression VisitColumn(ColumnExpression columnExpression)
        {
            if (this._writeTarget == null || columnExpression.TableAlias != this._writeTarget.Alias)
            {
                return base.VisitColumn(columnExpression);
            }

            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            string table = helper.DelimitIdentifier(this._writeTarget.Name);
            string column = helper.DelimitIdentifier(columnExpression.Name);
            base.Sql.Append(table).Append(".").Append(column);
            return columnExpression;
        }

        protected override Expression VisitSqlParameter(SqlParameterExpression parameter)
        {
            // ODBC requires a binding for every occurrence, even when EF reuses a parameter.
            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            string name = $"{parameter.Name}_{base.Sql.Parameters.Count}";
            string parameterName = helper.GenerateParameterName(name);
            RelationalTypeMapping mapping = parameter.TypeMapping ?? this._typeMappingSource.GetMapping(parameter.Type);
            base.Sql.AddParameter(parameter.InvariantName, parameterName, mapping, parameter.IsNullable);

            base.Sql.Append("?");
            return parameter;
        }

        protected override Expression VisitSqlBinary(SqlBinaryExpression binary)
        {
            if (binary.OperatorType is ExpressionType.Equal or ExpressionType.NotEqual
                or ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual)
            {
                OpenEdgeLargeObject.EnsureComparable(binary.Left.TypeMapping);
                OpenEdgeLargeObject.EnsureComparable(binary.Right.TypeMapping);
            }

            if (binary.OperatorType is not (ExpressionType.Modulo or ExpressionType.Divide) || !binary.Type.IsInteger())
            {
                return base.VisitSqlBinary(binary);
            }

            // Char is stored as text and UInt64 as DECIMAL. MOD on that decimal
            // can lose precision and a scale-zero cast rounds instead of truncating.
            Type type = binary.Type.UnwrapNullableType();
            RelationalTypeMapping mapping = this._typeMappingSource.GetMapping(type);
            if (mapping.DbType is not (DbType.Int16 or DbType.Int32 or DbType.Int64))
            {
                return base.VisitSqlBinary(binary);
            }

            // OpenEdge divides integers as DECIMAL and implements integer remainder as
            // MOD, returning BIGINT. Use the mapped width for unsigned results,
            // including BIGINT for UInt32, before the reader applies its converter.
            base.Sql.Append("CAST(");
            if (binary.OperatorType == ExpressionType.Modulo)
            {
                base.Sql.Append("MOD(");
                base.Visit(binary.Left);
                base.Sql.Append(", ");
                base.Visit(binary.Right);
                base.Sql.Append(")");
            }
            else
            {
                base.VisitSqlBinary(binary);
            }

            string storeType = type == typeof(int) ? "INT" : mapping.StoreType.ToUpperInvariant();
            base.Sql.Append(" AS ").Append(storeType).Append(")");
            return binary;
        }

        protected override string GetOperator(SqlBinaryExpression expression)
        {
            return expression.OperatorType == ExpressionType.Add && expression.Type == typeof(string)
                ? " || "
                : base.GetOperator(expression);
        }

        protected override void GenerateValues(ValuesExpression valuesExpression)
        {
            if (valuesExpression.RowValues is not { Count: > 0 } rows)
            {
                // Let EF report an empty or unexpanded collection using its standard diagnostics.
                base.GenerateValues(valuesExpression);
                return;
            }

            // OpenEdge needs a FROM clause for each row and derives column names from the first SELECT.
            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                if (rowIndex > 0)
                {
                    base.Sql.Append(" UNION ALL ");
                }

                base.Sql.Append("SELECT ");
                RowValueExpression row = rows[rowIndex];
                for (int columnIndex = 0; columnIndex < row.Values.Count; columnIndex++)
                {
                    if (columnIndex > 0)
                    {
                        base.Sql.Append(", ");
                    }

                    string alias = rowIndex == 0 ? valuesExpression.ColumnNames[columnIndex] : string.Empty;
                    ProjectionExpression projection = new ProjectionExpression(row.Values[columnIndex], alias);
                    this.VisitProjection(projection);
                }

                this.GeneratePseudoFromClause();
            }
        }

        protected override void GeneratePseudoFromClause()
        {
            // Every SELECT needs a source, including scalar queries such as Any() and All().
            base.Sql.Append(SINGLE_ROW_SOURCE);
        }

        protected override void GenerateLimitOffset(SelectExpression select)
        {
            if (select.Offset != null)
            {
                base.Sql.AppendLine().Append("OFFSET ");
                base.Visit(select.Offset);
                base.Sql.Append(" ROWS");
            }

            if (select.Limit != null)
            {
                if (select.Offset == null)
                {
                    base.Sql.AppendLine().Append("FETCH FIRST ");
                }
                else
                {
                    base.Sql.Append(" FETCH NEXT ");
                }

                base.Visit(select.Limit);
                base.Sql.Append(" ROWS ONLY");
            }
        }

        protected override Expression VisitSqlFunction(SqlFunctionExpression sqlFunctionExpression)
        {
            if (OpenEdgeJsonArguments.Guard(sqlFunctionExpression, this._typeMappingSource) is { } guarded)
            {
                return base.VisitCase(guarded);
            }

            if (this._projectionSource == null && OpenEdgeSearchCondition.RequiresScalarProjection(sqlFunctionExpression))
            {
                // Directly filtering on COALESCE over a correlated scalar subquery can
                // discard an empty result before the fallback runs (or fail in opt_mvrs).
                // The one-row source evaluates the same expression as a projection.
                base.Sql.Append("(SELECT ");
                base.VisitSqlFunction(sqlFunctionExpression);
                base.Sql.Append(SINGLE_ROW_SOURCE).Append(")");
                return sqlFunctionExpression;
            }

            if (sqlFunctionExpression is { IsBuiltIn: true, Name: "LENGTH" or "LOCATE", Arguments: { } arguments })
            {
                // A null search parameter becomes an untyped NULL during EF's nullability pass.
                // OpenEdge needs a concrete character type to resolve the function overload.
                SqlExpression[]? typed = null;
                for (int i = 0; i < arguments.Count; i++)
                {
                    if (arguments[i] is SqlConstantExpression { Value: null, TypeMapping: { } mapping } argument
                        && argument.Type == typeof(string))
                    {
                        typed ??= [.. arguments];
                        typed[i] = new SqlUnaryExpression(ExpressionType.Convert, argument, typeof(string), mapping);
                    }
                }

                if (typed != null)
                {
                    sqlFunctionExpression = sqlFunctionExpression.Update(null, typed);
                }
            }

            // EF supplies an Int32 zero for SUM's fallback even when SUM returns long.
            // OpenEdge infers the width of COALESCE from its last argument. Type
            // the fallback before evaluation so a UInt32 can fit and a SMALLINT
            // result still reaches the reader as Int16.
            if (sqlFunctionExpression is
                {
                    IsBuiltIn: true,
                    Name: "COALESCE",
                    Arguments: [SqlExpression value, SqlConstantExpression fallback]
                })
            {
                RelationalTypeMapping? mapping = value.Type == typeof(long)
                    ? this._typeMappingSource.GetMapping(typeof(long))
                    : value.TypeMapping;
                if (mapping?.DbType is DbType.Int16 or DbType.Int64)
                {
                    SqlUnaryExpression typedFallback = new SqlUnaryExpression(
                        ExpressionType.Convert, fallback, value.Type, mapping);
                    SqlFunctionExpression coalesce = sqlFunctionExpression.Update(null, [value, typedFallback]);
                    return base.VisitSqlFunction(coalesce);
                }
            }

            // OpenEdge returns BIGINT for COUNT and DECIMAL for an integral SUM.
            // Match the width of EF's typed ODBC read, preserving LongCount as BIGINT.
            Type resultType = sqlFunctionExpression.Type;
            string? cast = sqlFunctionExpression.Name switch
            {
                "COUNT" or "SUM" when resultType == typeof(int) => "INT",
                "SUM" when resultType == typeof(long) => "BIGINT",
                _ => null
            };

            if (!sqlFunctionExpression.IsBuiltIn || cast == null)
            {
                return base.VisitSqlFunction(sqlFunctionExpression);
            }

            base.Sql.Append("CAST(");
            base.VisitSqlFunction(sqlFunctionExpression);
            base.Sql.Append(" AS ").Append(cast).Append(")");
            return sqlFunctionExpression;
        }

        protected override Expression VisitJsonScalar(JsonScalarExpression expression)
        {
            // The EF materializer parses an entire JSON document from the projected CLOB.
            if (expression.Path.Count != 0)
            {
                throw new NotSupportedException("OpenEdge SQL cannot extract a path from a JSON document.");
            }

            return base.Visit(expression.Json);
        }

        protected override Expression VisitSelect(SelectExpression selectExpression)
        {
            // A scalar subquery has its own projection and filter scopes. Its
            // WHERE clause cannot inherit the enclosing SELECT list's fallback.
            SelectExpression? previous = this._projectionSource;
            this._projectionSource = null;
            Expression result = base.VisitSelect(selectExpression);
            this._projectionSource = previous;
            return result;
        }

        protected override void GenerateProjection(SelectExpression selectExpression)
        {
            SelectExpression? previous = this._projectionSource;
            this._projectionSource = selectExpression;
            base.GenerateProjection(selectExpression);
            this._projectionSource = previous;
        }

        protected override Expression VisitRowNumber(RowNumberExpression rowNumberExpression)
        {
            if (this._projectionSource is not
                {
                    Tables: [_, ..],
                    GroupBy.Count: 0, Having: null, IsDistinct: false
                } source)
            {
                return base.VisitRowNumber(rowNumberExpression);
            }

            RelationalTypeMapping boolean = this._typeMappingSource.GetMapping(typeof(bool));
            OpenEdgeRowNumberPredicate builder = new OpenEdgeRowNumberPredicate(boolean);
            SqlExpression? predicate = builder.Create(source, rowNumberExpression);
            if (predicate == null)
            {
                return base.VisitRowNumber(rowNumberExpression);
            }

            base.Sql.Append("(SELECT COUNT(*) FROM ");
            base.Visit(builder.Tables[0]);
            for (int i = 1; i < builder.Tables.Count; i++)
            {
                base.Sql.AppendLine();
                base.Visit(builder.Tables[i]);
            }

            base.Sql.Append(" WHERE ");
            base.Visit(predicate);
            base.Sql.Append(")");
            return rowNumberExpression;
        }


        /// <inheritdoc />
        protected override Expression VisitOrdering(OrderingExpression orderingExpression)
        {
            // OpenEdge sorts NULL above every value. LINQ's default comparer puts
            // it below every value, so reverse the null bucket with the key.
            if (orderingExpression.Expression is ColumnExpression { IsNullable: true } column)
            {
                base.Sql.Append("CASE WHEN ");
                this.VisitColumn(column);
                base.Sql.Append(" IS NULL THEN 0 ELSE 1 END");
                base.Sql.Append(orderingExpression.IsAscending ? ", " : " DESC, ");
            }

            return base.VisitOrdering(orderingExpression);
        }

        protected override Expression VisitProjection(ProjectionExpression projection)
        {
            SqlExpression value = PreserveStringLength(projection.Expression);
            if (value != projection.Expression)
            {
                return base.VisitProjection(projection.Update(value));
            }

            if (value.TypeMapping is { } mapping
                && (value is SqlConstantExpression { Value: null }
                    || value is SqlConstantExpression or CaseExpression && mapping.DbType is DbType.Int16 or DbType.Int64))
            {
                // A typed NULL preserves the column across UNION branches. OpenEdge
                // also reports integer literals and CASE results as INTEGER unless
                // the projection specifies the width expected by EF's typed reader.
                SqlUnaryExpression typed = new SqlUnaryExpression(ExpressionType.Convert, value, value.Type, mapping);
                return base.VisitProjection(projection.Update(typed));
            }

            if (value.Type != typeof(bool) || value.TypeMapping?.Converter != null)
            {
                return base.VisitProjection(projection);
            }

            if (value is ColumnExpression { IsNullable: true } or ScalarSubqueryExpression or CaseExpression
                || value is ColumnExpression column
                && this._projectionSource?.Tables is [FromSqlExpression raw] && column.TableAlias == raw.Alias)
            {
                // CASE, scalar subqueries and raw SQL can yield NULL even for a required
                // model property. Preserve that third value through the BIT conversion.
                base.Sql.Append("CAST(");
                base.Visit(value);
                base.Sql.Append(" AS INT)");
            }
            else
            {
                base.Sql.Append("CASE WHEN ");
                bool previous = this._insideCase;
                this._insideCase = true;
                base.Visit(value);
                this._insideCase = previous;
                if (!OpenEdgeSearchCondition.IsPredicate(value))
                {
                    base.Sql.Append(" = 1");
                }

                base.Sql.Append(" THEN 1 ELSE 0 END");
            }

            if (!string.IsNullOrEmpty(projection.Alias))
            {
                string alias = base.Dependencies.SqlGenerationHelper.DelimitIdentifier(projection.Alias);
                base.Sql.Append(" AS ").Append(alias);
            }

            return projection;
        }

        protected override Expression VisitCase(CaseExpression expression)
        {
            if (expression.Type == typeof(string) || expression.ElseResult is SqlParameterExpression
                || expression.WhenClauses.Any(clause => clause.Result is SqlParameterExpression))
            {
                CaseWhenClause[] cases = new CaseWhenClause[expression.WhenClauses.Count];
                for (int index = 0; index < cases.Length; index++)
                {
                    CaseWhenClause clause = expression.WhenClauses[index];
                    cases[index] = new CaseWhenClause(clause.Test, PrepareCaseResult(clause.Result));
                }

                SqlExpression? fallback = expression.ElseResult == null ? null : PrepareCaseResult(expression.ElseResult);
                expression = expression.Update(expression.Operand, cases, fallback);
            }

            bool previous = this._insideCase;
            this._insideCase = true;
            Expression visited = base.VisitCase(expression);
            this._insideCase = previous;
            return visited;
        }

        // A CASE used in a predicate can have only bound values in THEN and
        // ELSE. Supply each marker's store type without embedding its value.
        private static SqlExpression PrepareCaseResult(SqlExpression value)
            => value is SqlParameterExpression { TypeMapping: { } mapping }
                ? new SqlUnaryExpression(ExpressionType.Convert, value, value.Type, mapping)
                : PreserveStringLength(value);

        private static SqlExpression PreserveStringLength(SqlExpression expression)
        {
            // CASE and UNION treat string literals as fixed-width CHAR, padding shorter
            // discriminator values. Explicit VARCHAR keeps significant trailing spaces intact.
            if (expression is not SqlConstantExpression { Value: string text, TypeMapping: { Converter: null } mapping })
            {
                return expression;
            }

            int width = Math.Max(1, Encoding.UTF8.GetByteCount(text));
            RelationalTypeMapping variable = mapping.WithStoreTypeAndSize($"VARCHAR({width})", width);
            return new SqlUnaryExpression(ExpressionType.Convert, expression, expression.Type, variable);
        }

        protected override void GenerateExists(ExistsExpression expression, bool negated)
        {
            if (!this._insideCase)
            {
                base.GenerateExists(expression, negated);
                return;
            }

            this.BeginScalarPredicate();
            base.GenerateExists(expression, negated);
            this.EndScalarPredicate();
        }

        protected override void GenerateLike(LikeExpression expression, bool negated)
        {
            if (expression.Pattern is ColumnExpression { TypeMapping: StringTypeMapping mapping } column)
            {
                // OpenEdge accepts an expression as a LIKE pattern but rejects a qualified column.
                // Use the pattern's own width, which can be greater than the value being matched.
                OpenEdgeLargeObject.EnsureComparable(mapping);
                int width = mapping.Size ?? OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE;
                RelationalTypeMapping target = mapping.WithStoreTypeAndSize($"VARCHAR({width})", width);
                SqlUnaryExpression pattern = new SqlUnaryExpression(ExpressionType.Convert, column, column.Type, target);
                expression = expression.Update(expression.Match, pattern, expression.EscapeChar);
            }

            base.GenerateLike(expression, negated);
        }

        protected override void GenerateIn(InExpression expression, bool negated)
        {
            OpenEdgeLargeObject.EnsureComparable(expression.Item.TypeMapping);
            ValuesExpression? rows = GetNullableConstantRows(expression);
            bool scalar = this._insideCase && (expression.Subquery != null || rows != null);
            if (scalar)
            {
                this.BeginScalarPredicate();
            }

            if (rows == null)
            {
                base.GenerateIn(this.TypeBooleanParameters(expression), negated);
            }
            else
            {
                // OpenEdge rejects NULL in a literal list. A one-column subquery retains
                // SQL's unknown result on a miss, including for NOT IN.
                base.Visit(expression.Item);
                base.Sql.Append(negated ? " NOT IN (" : " IN (");
                this.GenerateValues(rows);
                base.Sql.Append(")");
            }

            if (scalar)
            {
                this.EndScalarPredicate();
            }
        }

        private InExpression TypeBooleanParameters(InExpression expression)
        {
            if (expression.Item.TypeMapping is not OpenEdgeBoolTypeMapping { Converter: null }
                || expression.Values is not { Count: > 0 } values)
            {
                return expression;
            }

            // A BIT column projected through UNION ALL becomes an integer CASE.
            // The driver cannot infer the IN marker types from that projection.
            SqlExpression[]? typed = null;
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] is SqlParameterExpression { TypeMapping: OpenEdgeBoolTypeMapping { Converter: null } } parameter)
                {
                    typed ??= [.. values];
                    typed[i] = new SqlUnaryExpression(ExpressionType.Convert, parameter, typeof(int),
                        this._typeMappingSource.GetMapping(typeof(int)));
                }
            }

            return typed == null ? expression : expression.Update(expression.Item, typed);
        }

        private static ValuesExpression? GetNullableConstantRows(InExpression expression)
        {
            if (expression.Values is not { Count: > 0 } values)
            {
                return null;
            }

            bool hasNull = false;
            foreach (SqlExpression value in values)
            {
                // Parameters cannot be moved into SELECT lists on the OpenEdge wire driver.
                if (value is not SqlConstantExpression literal)
                {
                    return null;
                }

                hasNull |= literal.Value == null;
            }

            if (!hasNull)
            {
                return null;
            }

            RowValueExpression[] rows = new RowValueExpression[values.Count];
            for (int index = 0; index < values.Count; index++)
            {
                rows[index] = new RowValueExpression([values[index]]);
            }

            return new ValuesExpression(null, rows, [string.Empty]);
        }

        private void BeginScalarPredicate()
        {
            // OpenEdge rejects EXISTS/IN subqueries directly inside CASE WHEN. Filtering
            // its single-row catalog table yields exactly one or zero matching rows.
            this._insideCase = false;
            base.Sql.Append("(SELECT CAST(COUNT(*) AS INT)").Append(SINGLE_ROW_SOURCE).Append(" WHERE ");
        }

        private void EndScalarPredicate()
        {
            base.Sql.Append(") = 1");
            this._insideCase = true;
        }
    }
}
