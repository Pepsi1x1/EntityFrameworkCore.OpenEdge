using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Reads integer CASE results and BIT columns projected through a value converter.</summary>
    public class OpenEdgeBoolTypeMapping : BoolTypeMapping
    {
        private static readonly MethodInfo GetInt32Method
            = typeof(DbDataReader).GetRuntimeMethod(nameof(DbDataReader.GetInt32), [typeof(int)])!;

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
            => base.Converter == null ? GetInt32Method : base.GetDataReaderMethod();

        /// <inheritdoc />
        public override Expression CustomizeDataReaderExpression(Expression expression)
        {
            if (base.Converter != null)
            {
                return base.CustomizeDataReaderExpression(expression);
            }

            // The query generator emits CASE expressions for unconverted boolean projections.
            ConstantExpression zero = Expression.Constant(0);
            return Expression.NotEqual(expression, zero);
        }

        /// <inheritdoc />
        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenEdgeBoolTypeMapping(parameters);
    }
}
