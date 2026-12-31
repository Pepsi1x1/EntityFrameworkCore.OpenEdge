using Microsoft.EntityFrameworkCore.Query;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Creates the OpenEdge SQL translator for each LINQ translation scope.</summary>
    public sealed class OpenEdgeSqlTranslatingExpressionVisitorFactory(
        RelationalSqlTranslatingExpressionVisitorDependencies dependencies)
        : IRelationalSqlTranslatingExpressionVisitorFactory
    {
        /// <inheritdoc />
        public RelationalSqlTranslatingExpressionVisitor Create(
            QueryCompilationContext queryCompilationContext,
            QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
            => new OpenEdgeSqlTranslatingExpressionVisitor(
                dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor);
    }
}
