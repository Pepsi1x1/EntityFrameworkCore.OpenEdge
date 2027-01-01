#nullable enable

using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update.Internal
{
    /// <summary>Creates tracked commands that retain EF's JSON encoding for individual values.</summary>
    internal sealed class OpenEdgeModificationCommandFactory : IModificationCommandFactory
    {
        /// <inheritdoc />
        public IModificationCommand CreateModificationCommand(in ModificationCommandParameters modificationCommandParameters)
            => new TrackedCommand(modificationCommandParameters);

        /// <inheritdoc />
        public INonTrackedModificationCommand CreateNonTrackedModificationCommand(
            in NonTrackedModificationCommandParameters modificationCommandParameters)
            => new ModificationCommand(modificationCommandParameters);

        private sealed class TrackedCommand(in ModificationCommandParameters parameters) : ModificationCommand(parameters)
        {
            protected override void ProcessSinglePropertyJsonUpdate(ref ColumnModificationParameters parameters)
            {
                // Keep the document's CLOB mapping. The parameter will carry the whole
                // document after the batch applies this fragment to the locked row.
                IProperty property = parameters.Property!;
                JsonValueReaderWriter writer = property.GetJsonValueReaderWriter()
                    ?? property.GetTypeMapping().JsonValueReaderWriter
                    ?? throw new InvalidOperationException($"No JSON writer for '{property.Name}'.");
                string fragment = parameters.Value == null && !writer.HandlesNullWrites
                    ? "null"
                    : writer.ToJsonString(parameters.Value!);
                parameters = parameters with { Value = fragment };
            }
        }
    }
}
