using Microsoft.EntityFrameworkCore.Query;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal
{
    /// <summary>
    /// Provides method call translators for OpenEdge.
    /// </summary>
    public class OpenEdgeMethodCallTranslatorProvider : RelationalMethodCallTranslatorProvider
    {
        /// <inheritdoc />
        public OpenEdgeMethodCallTranslatorProvider(RelationalMethodCallTranslatorProviderDependencies dependencies)
            : base(dependencies)
        {
            base.AddTranslators([
                new OpenEdgeStringMethodCallTranslator(dependencies.SqlExpressionFactory),
                new OpenEdgeDateOnlyMethodCallTranslator(dependencies.SqlExpressionFactory),
                new OpenEdgeMathMethodCallTranslator(dependencies.SqlExpressionFactory),
                new OpenEdgeConvertMethodCallTranslator(dependencies.SqlExpressionFactory),
                new OpenEdgeDelimitedEnumContainsTranslator(
                    dependencies.SqlExpressionFactory,
                    dependencies.RelationalTypeMappingSource)
            ]);
        }
    }
}
