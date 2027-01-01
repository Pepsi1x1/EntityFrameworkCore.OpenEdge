using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query;

namespace EntityFrameworkCore.OpenEdge.Query.Internal
{
    /// <summary>Creates OpenEdge contexts for runtime translation and EF query precompilation.</summary>
    public sealed class OpenEdgeQueryCompilationContextFactory(
        QueryCompilationContextDependencies dependencies,
        RelationalQueryCompilationContextDependencies relationalDependencies) : IQueryCompilationContextFactory
    {
        /// <inheritdoc />
        public QueryCompilationContext Create(bool async)
            => new OpenEdgeQueryCompilationContext(dependencies, relationalDependencies, async);

        /// <inheritdoc />
        [Experimental(OpenEdgeQueryCompilationContext.PRECOMPILED_QUERY_DIAGNOSTIC)]
        public QueryCompilationContext CreatePrecompiled(bool async)
            => new OpenEdgeQueryCompilationContext(dependencies, relationalDependencies, async, precompiling: true);
    }
}
