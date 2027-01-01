#nullable enable

using System;
using System.Data;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EntityFrameworkCore.OpenEdge.Infrastructure.Internal
{
    /// <summary>Validates OpenEdge key generation across tables in an inheritance hierarchy.</summary>
    public sealed class OpenEdgeModelValidator(
        ModelValidatorDependencies dependencies,
        RelationalModelValidatorDependencies relationalDependencies)
        : RelationalModelValidator(dependencies, relationalDependencies)
    {
        /// <inheritdoc />
        protected override void ValidateValueGeneration(IKey key, IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
        {
            if (key.DeclaringEntityType.GetMappingStrategy() != RelationalAnnotationNames.TpcMappingStrategy
                || key.DeclaringEntityType.BaseType != null
                || key.Properties is not [IProperty property]
                || property.GetValueGeneratorFactory() != OpenEdgePropertyBuilderExtensions.SharedProcedureKeyFactory)
            {
                base.ValidateValueGeneration(key, logger);
                return;
            }

            // A shared allocator produces unique keys across the hierarchy. Each concrete
            // entity must actually retrieve its key instead of relying on a table default.
            foreach (IEntityType type in key.DeclaringEntityType.GetDerivedTypesInclusive().Where(t => !t.ClrType.IsAbstract))
            {
                IStoredProcedure? procedure = type.GetInsertStoredProcedure();
                if (procedure?.FindParameter(property.Name)?.Direction is not (ParameterDirection.Output or ParameterDirection.InputOutput)
                    && procedure?.FindResultColumn(property.Name) == null)
                {
                    throw new InvalidOperationException(
                        $"The insert procedure for '{type.DisplayName()}' must return the shared OpenEdge key '{property.Name}'.");
                }
            }
        }
    }
}
