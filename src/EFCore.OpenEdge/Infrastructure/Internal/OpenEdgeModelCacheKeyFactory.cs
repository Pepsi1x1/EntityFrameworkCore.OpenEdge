using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EntityFrameworkCore.OpenEdge.Infrastructure.Internal
{
    /// <summary>Contexts using different default schemas require distinct relational models.</summary>
    public sealed class OpenEdgeModelCacheKeyFactory(ModelCacheKeyFactoryDependencies dependencies)
        : ModelCacheKeyFactory(dependencies)
    {
        /// <inheritdoc />
        public override object Create(DbContext context, bool designTime)
        {
            IDbContextOptions options = context.GetService<IDbContextOptions>();
            string schema = options.FindExtension<OpenEdgeOptionsExtension>()?.DefaultSchema;
            object key = base.Create(context, designTime);
            return (key, schema);
        }
    }
}
