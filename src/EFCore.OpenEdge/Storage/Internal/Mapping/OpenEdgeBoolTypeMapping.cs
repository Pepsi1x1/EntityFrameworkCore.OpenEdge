using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Reads OpenEdge BIT columns and the integer results of boolean SQL projections.</summary>
    public class OpenEdgeBoolTypeMapping : BoolTypeMapping
    {
        /// <summary>The OpenEdge mapping used by compiled models for a BIT column.</summary>
        public new static OpenEdgeBoolTypeMapping Default { get; } = new OpenEdgeBoolTypeMapping();

        private static readonly MethodInfo GetValueMethod
            = typeof(DbDataReader).GetRuntimeMethod(nameof(DbDataReader.GetValue), [typeof(int)])!;

        /// <summary>Maps OpenEdge BIT values.</summary>
        public OpenEdgeBoolTypeMapping()
            : base("bit")
        {
        }

        /// <summary>Clones the mapping with model-specific facets and converters.</summary>
        protected OpenEdgeBoolTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        /// <inheritdoc />
        public override MethodInfo GetDataReaderMethod()
            => base.Converter == null ? GetValueMethod : base.GetDataReaderMethod();

        /// <inheritdoc />
        public override Expression CustomizeDataReaderExpression(Expression expression)
        {
            if (base.Converter != null)
            {
                return base.CustomizeDataReaderExpression(expression);
            }

            // Raw SQL returns BIT as Boolean. Generated CASE and CAST projections return Int32.
            // Read once and unbox only those types so unexpected values still fail materialization.
            ParameterExpression value = Expression.Variable(typeof(object), "bitValue");
            BinaryExpression read = Expression.Assign(value, expression);
            TypeBinaryExpression isBit = Expression.TypeIs(value, typeof(bool));
            UnaryExpression bit = Expression.Convert(value, typeof(bool));
            UnaryExpression integer = Expression.Convert(value, typeof(int));
            BinaryExpression nonzero = Expression.NotEqual(integer, Expression.Constant(0));
            ConditionalExpression result = Expression.Condition(isBit, bit, nonzero);
            return Expression.Block([value], read, result);
        }

        /// <inheritdoc />
        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeBoolTypeMapping(parameters);
    }
}
