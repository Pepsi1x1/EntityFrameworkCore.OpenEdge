#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Maps EF's affected-row return value to the final OpenEdge OUT parameter.</summary>
    internal sealed class OpenEdgeRowsAffectedConvention : IModelFinalizingConvention
    {
        /// <inheritdoc />
        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            foreach (IConventionEntityType entity in modelBuilder.Metadata.GetEntityTypes())
            {
                MapReturnValue(entity.GetUpdateStoredProcedure());
                MapReturnValue(entity.GetDeleteStoredProcedure());
            }
        }

        private static void MapReturnValue(IConventionStoredProcedure? procedure)
        {
            if (procedure?.IsRowsAffectedReturned != true)
            {
                return;
            }

            // OpenEdge CALL binds parameters in declaration order. Convert the mapping before
            // EF builds the relational model so it binds and reads the same output position.
            HashSet<string> names = procedure.Parameters.Select(parameter => parameter.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            procedure.SetIsRowsAffectedReturned(false);
            IConventionStoredProcedureParameter output = procedure.AddRowsAffectedParameter()
                ?? throw new InvalidOperationException($"Cannot map the row count for procedure '{procedure.Name}'.");

            if (names.Contains(output.Name))
            {
                int limit = procedure.EntityType.Model.GetMaxIdentifierLength();
                string name = OpenEdgeIdentifier.ReserveName(output.Name, names, limit);
                output.SetName(name);
            }
        }
    }
}
