using System;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    public class OpenEdgeSqlGenerationHelper : RelationalSqlGenerationHelper, IOpenEdgeSqlGenerationHelper
    {
        /// <inheritdoc />
        public OpenEdgeSqlGenerationHelper(RelationalSqlGenerationHelperDependencies dependencies)
            : base(dependencies)
        {
        }

        public override string StatementTerminator { get; } = "";

        // The driver accepts one statement without a terminator. Exported scripts need separators.
        public override string BatchTerminator => ";";

        /// <inheritdoc />
        public override string StartTransactionStatement => "-- OpenEdge starts transactions implicitly. Disable autocommit in the SQL client.";

        /// <inheritdoc />
        public override string CommitTransactionStatement => "COMMIT";

        /// <inheritdoc />
        public override string GenerateCreateSavepointStatement(string name) => throw SavepointError();

        /// <inheritdoc />
        public override string GenerateRollbackToSavepointStatement(string name) => throw SavepointError();

        /// <inheritdoc />
        public override string GenerateReleaseSavepointStatement(string name) => throw SavepointError();

        private static NotSupportedException SavepointError()
            => new NotSupportedException("OpenEdge ODBC transactions do not support savepoints.");

        /// <inheritdoc />
        public override string GenerateParameterNamePlaceholder(string name)
        {
            // EF formats FromSql arguments before building the command. Keep their identity
            // until the binder can order and repeat inputs according to their SQL occurrences.
            ArgumentException.ThrowIfNullOrEmpty(name);
            ReadOnlySpan<char> identifier = name.AsSpan(name.StartsWith('@') ? 1 : 0);
            if (identifier.IsEmpty)
            {
                throw new ArgumentException("An OpenEdge parameter marker requires a name.", nameof(name));
            }

            foreach (char character in identifier)
            {
                if (!OpenEdgeParameterBinder.IsNameCharacter(character))
                {
                    throw new ArgumentException("The parameter name contains an invalid OpenEdge marker character.", nameof(name));
                }
            }

            return base.GenerateParameterNamePlaceholder(name);
        }

        /// <summary>Writes emit positional parameters in command order, one binding per occurrence.</summary>
        public override void GenerateParameterNamePlaceholder(StringBuilder builder, string name) => builder.Append('?');

        /// <inheritdoc />
        public override void DelimitIdentifier(StringBuilder builder, string identifier)
        {
            // Row ID cannot be delimited in OpenEdge
            if (string.Equals(identifier, "rowid", StringComparison.OrdinalIgnoreCase))
            {
                base.EscapeIdentifier(builder, identifier);
                return;
            }

            base.DelimitIdentifier(builder, identifier);
        }

        /// <inheritdoc />
        public override string DelimitIdentifier(string identifier)
        {
            // Row ID cannot be delimited in OpenEdge
            if (string.Equals(identifier, "rowid", StringComparison.OrdinalIgnoreCase))
            {
                return base.EscapeIdentifier(identifier);
            }

            return base.DelimitIdentifier(identifier);
        }
    }
}
