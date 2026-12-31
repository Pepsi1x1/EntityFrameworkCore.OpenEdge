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

        private static System.NotSupportedException SavepointError()
            => new System.NotSupportedException("OpenEdge ODBC transactions do not support savepoints.");

        // EF needs distinct parameter names even though ODBC binds by position.
        /// <inheritdoc />
        public override string GenerateParameterNamePlaceholder(string name) => "?";

        /// <inheritdoc />
        public override void GenerateParameterNamePlaceholder(StringBuilder builder, string name) => builder.Append('?');

        /// <inheritdoc />
        public override void DelimitIdentifier(StringBuilder builder, string identifier)
        {
            // Row ID cannot be delimited in OpenEdge
            if (string.Equals(identifier, "rowid", System.StringComparison.OrdinalIgnoreCase))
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
            if (string.Equals(identifier, "rowid", System.StringComparison.OrdinalIgnoreCase))
            {
                return base.EscapeIdentifier(identifier);
            }

            return base.DelimitIdentifier(identifier);
        }
    }
}
