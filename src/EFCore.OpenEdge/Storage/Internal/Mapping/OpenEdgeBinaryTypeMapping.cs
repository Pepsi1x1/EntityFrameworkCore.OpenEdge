using System;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Formats OpenEdge binary constants with the case-sensitive hexadecimal prefix.</summary>
    public sealed class OpenEdgeBinaryTypeMapping : ByteArrayTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for the default binary large object.</summary>
        public new static OpenEdgeBinaryTypeMapping Default { get; } = new OpenEdgeBinaryTypeMapping($"blob({OpenEdgeTypeMappingSource.LOB_MAX_SIZE})");

        /// <summary>Creates a mapping for binary, varbinary or blob values.</summary>
        public OpenEdgeBinaryTypeMapping(string storeType, int? size = null)
            : base(storeType, System.Data.DbType.Binary, size)
        {
        }

        private OpenEdgeBinaryTypeMapping(RelationalTypeMappingParameters parameters) : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeBinaryTypeMapping(parameters);

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            string bytes = Convert.ToHexString((byte[])value);
            return $"x'{bytes}'";
        }
    }
}
