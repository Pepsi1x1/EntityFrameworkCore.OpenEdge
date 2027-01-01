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
        /// <inheritdoc />
        public override ConventionSet CreateConventionSet()
        {
            ConventionSet conventions = base.CreateConventionSet();
            RelationalMaxIdentifierLengthConvention identifierLength = new RelationalMaxIdentifierLengthConvention(
                OpenEdgeIdentifier.MAX_LENGTH, base.Dependencies, base.RelationalDependencies);
            conventions.Add(identifierLength);
            OpenEdgeJoinTableConvention joins = new OpenEdgeJoinTableConvention();
            ConventionSet.AddBefore(conventions.ModelFinalizingConventions, joins, typeof(SharedTableConvention));
            conventions.Add(new OpenEdgeForeignKeyNameConvention());
            conventions.Add(new OpenEdgeIndexNameConvention());
            conventions.Add(new OpenEdgeDeleteConvention());
            conventions.Add(new OpenEdgeJsonIndexConvention());
            conventions.Add(new OpenEdgeConcurrencyConvention());
            conventions.Add(new OpenEdgeRowsAffectedConvention());
            return conventions;
        }
    }
}
