using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Sets OpenEdge naming limits and relationship conventions.</summary>
    public class OpenEdgeRelationalConventionSetBuilder(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
        : RelationalConventionSetBuilder(dependencies, relationalDependencies)
    {
        private const int MAX_IDENTIFIER_LENGTH = 32;

        /// <inheritdoc />
        public override ConventionSet CreateConventionSet()
        {
            ConventionSet conventions = base.CreateConventionSet();
            RelationalMaxIdentifierLengthConvention identifierLength = new RelationalMaxIdentifierLengthConvention(
                MAX_IDENTIFIER_LENGTH, base.Dependencies, base.RelationalDependencies);
            conventions.Add(identifierLength);
            OpenEdgeDeleteConvention delete = new OpenEdgeDeleteConvention(base.Dependencies);
            conventions.Replace<CascadeDeleteConvention>(delete);
            return conventions;
        }

        private sealed class OpenEdgeDeleteConvention(ProviderConventionSetBuilderDependencies dependencies)
            : CascadeDeleteConvention(dependencies)
        {
            // OpenEdge enforces the relationship but has no ON DELETE CASCADE clause.
            protected override DeleteBehavior GetTargetDeleteBehavior(IConventionForeignKey foreignKey)
                => foreignKey.IsRequired ? DeleteBehavior.ClientCascade : DeleteBehavior.ClientSetNull;
        }
    }
}
