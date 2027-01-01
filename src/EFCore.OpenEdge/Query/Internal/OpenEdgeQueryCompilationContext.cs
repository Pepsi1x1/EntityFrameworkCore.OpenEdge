using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query;

namespace EntityFrameworkCore.OpenEdge.Query.Internal
{
    /// <summary>Enables EF to resolve model metadata at runtime in generated query code.</summary>
    internal sealed class OpenEdgeQueryCompilationContext : RelationalQueryCompilationContext
    {
        internal const string PRECOMPILED_QUERY_DIAGNOSTIC = "EF9100";

        internal OpenEdgeQueryCompilationContext(
            QueryCompilationContextDependencies dependencies,
            RelationalQueryCompilationContextDependencies relationalDependencies,
            bool async)
            : base(dependencies, relationalDependencies, async)
        {
        }

        [Experimental(PRECOMPILED_QUERY_DIAGNOSTIC)]
        internal OpenEdgeQueryCompilationContext(
            QueryCompilationContextDependencies dependencies,
            RelationalQueryCompilationContextDependencies relationalDependencies,
            bool async,
            bool precompiling)
            : base(dependencies, relationalDependencies, async, precompiling)
        {
        }

        // EF needs this capability on both compilation paths to lift keys and other
        // model objects instead of embedding runtime-only constants in the shaper.
        /// <inheritdoc />
        [Experimental(PRECOMPILED_QUERY_DIAGNOSTIC)]
        public override bool SupportsPrecompiledQuery => true;
    }
}
