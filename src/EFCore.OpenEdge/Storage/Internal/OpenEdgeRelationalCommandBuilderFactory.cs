using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Supplies OpenEdge commands for raw SQL and pooled query execution.</summary>
    internal sealed class OpenEdgeRelationalCommandBuilderFactory(RelationalCommandBuilderDependencies dependencies)
        : RelationalCommandBuilderFactory(dependencies)
    {
        /// <inheritdoc />
        public override IRelationalCommandBuilder Create()
            => new OpenEdgeRelationalCommandBuilder(base.Dependencies);
    }
}
