using System;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Maps OpenEdge time of day to a whole-second ODBC TIME value.</summary>
    public sealed class OpenEdgeTimeTypeMapping : TimeSpanTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for a TIME column.</summary>
        public new static OpenEdgeTimeTypeMapping Default { get; } = new OpenEdgeTimeTypeMapping();

        /// <summary>Creates a time of day mapping.</summary>
        public OpenEdgeTimeTypeMapping() : base("time", System.Data.DbType.Time)
        {
        }

        private OpenEdgeTimeTypeMapping(RelationalTypeMappingParameters parameters) : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeTimeTypeMapping(parameters);

        protected override string GenerateNonNullSqlLiteral(object value)
            => FormattableString.Invariant($"{{t '{value:hh\\:mm\\:ss}'}}");
    }
}
