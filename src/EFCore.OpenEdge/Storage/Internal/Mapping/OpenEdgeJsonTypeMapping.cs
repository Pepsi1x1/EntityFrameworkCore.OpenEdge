using System;
using System.Data.Common;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Maps EF structural JSON documents to OpenEdge character storage.</summary>
    public sealed class OpenEdgeJsonTypeMapping : StructuralJsonTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for a structural JSON CLOB.</summary>
        public static OpenEdgeJsonTypeMapping Default { get; } = new OpenEdgeJsonTypeMapping();

        private static readonly MethodInfo ReadString = typeof(DbDataReader)
            .GetMethod(nameof(DbDataReader.GetString), [typeof(int)])!;

        internal OpenEdgeJsonTypeMapping()
            : base("clob", typeof(JsonTypePlaceholder), System.Data.DbType.String)
        {
        }

        private OpenEdgeJsonTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        /// <inheritdoc />
        public override MethodInfo GetDataReaderMethod() => ReadString;

        /// <inheritdoc />
        public override Expression CustomizeDataReaderExpression(Expression expression)
            => Expression.Call(typeof(OpenEdgeJsonTypeMapping), nameof(ReadDocument), null, expression);

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeJsonTypeMapping(parameters);

        /// <inheritdoc />
        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter.Value is string json)
            {
                this.ValidateLength(json);
            }

            base.ConfigureParameter(parameter);
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            string json = (string)value;
            this.ValidateLength(json);
            string escaped = json.Replace("'", "''", StringComparison.Ordinal);
            return $"'{escaped}'";
        }

        private void ValidateLength(string json)
        {
            if (base.Size is int width && json.Length > width
                && string.Equals(base.StoreTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"The serialized JSON document exceeds the configured VARCHAR({width}) column width. "
                    + "Increase the container column size or use an unindexed CLOB.");
            }
        }

        /// <summary>
        /// Converts an ODBC text CLOB into the UTF-8 stream consumed by EF's JSON materializer.
        /// The method is called directly by precompiled queries in the application's assembly.
        /// </summary>
        public static MemoryStream ReadDocument(string json)
        {
            if (json.Length == 0)
            {
                throw new InvalidOperationException(RelationalStrings.JsonEmptyString);
            }

            byte[] document = Encoding.UTF8.GetBytes(json);
            return new MemoryStream(document, writable: false);
        }
    }
}
