using System;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Reads OpenEdge integers while preserving EF's type mismatch diagnostics for text columns.</summary>
    public sealed class OpenEdgeIntTypeMapping : IntTypeMapping
    {
        private static readonly MethodInfo GetFieldTypeMethod =
            typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldType), [typeof(int)])!;
        private static readonly MethodInfo GetValueMethod =
            typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetValue), [typeof(int)])!;

        /// <summary>Maps an OpenEdge INTEGER to Int32.</summary>
        public OpenEdgeIntTypeMapping()
            : base("integer")
        {
        }

        private OpenEdgeIntTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        /// <inheritdoc />
        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeIntTypeMapping(parameters);

        /// <inheritdoc />
        public override Expression CustomizeDataReaderExpression(Expression expression)
        {
            if (base.Converter != null
                || expression is not MethodCallExpression { Object: { } reader } read
                || read.Method != base.GetDataReaderMethod())
            {
                return base.CustomizeDataReaderExpression(expression);
            }

            // GetInt32 asks ODBC to convert text in the driver. Read text in its native
            // type so EF can diagnose an invalid cast, retaining GetInt32 for numeric fields.
            Expression ordinal = read.Arguments[0];
            MethodCallExpression fieldType = Expression.Call(reader, GetFieldTypeMethod, ordinal);
            ConstantExpression textType = Expression.Constant(typeof(string), typeof(Type));
            BinaryExpression isText = Expression.Equal(fieldType, textType);
            MethodCallExpression value = Expression.Call(reader, GetValueMethod, ordinal);
            UnaryExpression unbox = Expression.Convert(value, typeof(int));
            return Expression.Condition(isText, unbox, read);
        }
    }
}
