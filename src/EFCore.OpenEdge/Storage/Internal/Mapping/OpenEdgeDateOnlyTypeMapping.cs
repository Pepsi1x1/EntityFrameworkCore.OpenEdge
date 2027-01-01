using System;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>ODBC exposes SQL DATE as DateTime even for DateOnly properties.</summary>
    public class OpenEdgeDateOnlyTypeMapping : DateOnlyTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for a DATE column.</summary>
        public new static OpenEdgeDateOnlyTypeMapping Default { get; } = new OpenEdgeDateOnlyTypeMapping("date", System.Data.DbType.Date);

        private static readonly MethodInfo GetDateTimeMethod =
            typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetDateTime), [typeof(int)])!;

        /// <inheritdoc />
        public OpenEdgeDateOnlyTypeMapping(string storeType, DbType? dbType = null)
            : base(storeType, dbType)
        {
        }

        protected OpenEdgeDateOnlyTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        /// <inheritdoc />
        public override MethodInfo GetDataReaderMethod() => GetDateTimeMethod;

        /// <inheritdoc />
        public override Expression CustomizeDataReaderExpression(Expression expression)
            => Expression.Call(typeof(DateOnly), nameof(DateOnly.FromDateTime), null, expression);

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeDateOnlyTypeMapping(parameters);

        protected override string GenerateNonNullSqlLiteral(object value)
            => FormattableString.Invariant($"{{d '{value:yyyy-MM-dd}'}}");

        protected override void ConfigureParameter(DbParameter parameter)
        {
            base.ConfigureParameter(parameter);
            if (parameter.Value is DateOnly date)
            {
                parameter.Value = date.ToDateTime(TimeOnly.MinValue);
                parameter.DbType = System.Data.DbType.Date;
            }
        }
    }
}
