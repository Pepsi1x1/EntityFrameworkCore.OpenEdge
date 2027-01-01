using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Preserves EF's separate execution and redacted logging templates.</summary>
    internal sealed class OpenEdgeRelationalCommandBuilder(RelationalCommandBuilderDependencies dependencies)
        : RelationalCommandBuilder(dependencies)
    {
        /// <inheritdoc />
        public override IRelationalCommand Build()
        {
            IRelationalCommand template = base.Build();
            return new OpenEdgeRelationalCommand(base.Dependencies, template);
        }
    }
}
