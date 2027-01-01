using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Query;

/// <summary>Applies spatial null semantics without moving query operators to the client.</summary>
internal sealed class OpenEdgeGeometryQueryInterceptor : IQueryExpressionInterceptor
{
    /// <inheritdoc />
    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
        => OpenEdgeGeometryNullabilityVisitor.Query.Visit(queryExpression);
}
