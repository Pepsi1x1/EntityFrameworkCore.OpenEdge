using System;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Generates ODBC timestamp literals at OpenEdge millisecond precision.</summary>
    public sealed class OpenEdgeTimestampTypeMapping : DateTimeTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for a TIMESTAMP column.</summary>
        public new static OpenEdgeTimestampTypeMapping Default { get; } = new OpenEdgeTimestampTypeMapping("timestamp");

        /// <summary>Creates a mapping for an OpenEdge timestamp column.</summary>
        public OpenEdgeTimestampTypeMapping(string storeType)
            : base(storeType, System.Data.DbType.DateTime)
        {
        }

        private OpenEdgeTimestampTypeMapping(RelationalTypeMappingParameters parameters) : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeTimestampTypeMapping(parameters);

        protected override string GenerateNonNullSqlLiteral(object value)
            => FormattableString.Invariant($"{{ts '{value:yyyy-MM-dd HH:mm:ss.fff}'}}");
    }
}
