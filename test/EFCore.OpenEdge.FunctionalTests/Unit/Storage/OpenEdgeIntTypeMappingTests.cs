using System;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage
{
    /// <summary>Checks the Int32 reader expression with EF's raw SQL ordinal remapping.</summary>
    public sealed class OpenEdgeIntTypeMappingTests
    {
        /// <summary>Read the mapped field, preserving numeric reads and rejecting even numeric-looking text.</summary>
        [Theory]
        [InlineData("Chai", int.MinValue)]
        [InlineData("42", int.MaxValue)]
        public void ReadsTheMappedOrdinal(string text, int number)
        {
            OpenEdgeIntTypeMapping mapping = new OpenEdgeIntTypeMapping();
            ParameterExpression source = Expression.Parameter(typeof(DbDataReader), "reader");
            ParameterExpression ordinals = Expression.Parameter(typeof(int[]), "ordinals");
            ConstantExpression first = Expression.Constant(0);
            BinaryExpression ordinal = Expression.ArrayIndex(ordinals, first);
            MethodInfo method = mapping.GetDataReaderMethod();
            MethodCallExpression original = Expression.Call(source, method, ordinal);
            Expression customized = mapping.CustomizeDataReaderExpression(original);
            ConditionalExpression guard = Assert.IsAssignableFrom<ConditionalExpression>(customized);
            Assert.Same(original, guard.IfFalse);
            Expression<Func<DbDataReader, int[], int>> lambda =
                Expression.Lambda<Func<DbDataReader, int[], int>>(guard, source, ordinals);
            Func<DbDataReader, int[], int> read = lambda.Compile();

            using DataTable table = new DataTable { Locale = CultureInfo.InvariantCulture };
            table.Columns.Add("Label", typeof(string));
            table.Columns.Add("Number", typeof(int));
            table.Rows.Add(text, number);
            using DataTableReader reader = table.CreateDataReader();
            Assert.True(reader.Read());
            Assert.Equal(number, read(reader, [1, 0]));
            Assert.Throws<InvalidCastException>(() => read(reader, [0, 1]));
            Assert.Equal(text, reader.GetValue(0));
        }

        /// <summary>Interceptors can return a reader with no metadata for an integer projection.</summary>
        [Fact]
        public void SkipsFieldMetadataForReplacementReaders()
        {
            OpenEdgeIntTypeMapping mapping = new OpenEdgeIntTypeMapping();
            ParameterExpression source = Expression.Parameter(typeof(DbDataReader), "reader");
            ConstantExpression ordinal = Expression.Constant(0);
            MethodInfo method = mapping.GetDataReaderMethod();
            MethodCallExpression original = Expression.Call(source, method, ordinal);
            Expression customized = mapping.CustomizeDataReaderExpression(original);
            ConditionalExpression guard = Assert.IsAssignableFrom<ConditionalExpression>(customized);
            Expression<Func<DbDataReader, bool>> lambda = Expression.Lambda<Func<DbDataReader, bool>>(guard.Test, source);
            Func<DbDataReader, bool> needsNativeValue = lambda.Compile();

            // No columns are defined, so even asking for the first field's type would fail.
            using DataTable table = new DataTable { Locale = CultureInfo.InvariantCulture };
            using DataTableReader reader = table.CreateDataReader();
            Assert.False(needsNativeValue(reader));
            Assert.Same(original, guard.IfFalse);
        }

        /// <summary>Cloning a mapping with a converter must leave its provider reader in control.</summary>
        [Fact]
        public void PreservesConvertedReads()
        {
            OpenEdgeIntTypeMapping mapping = new OpenEdgeIntTypeMapping();
            EnumToNumberConverter<DayOfWeek, int> converter = new EnumToNumberConverter<DayOfWeek, int>();
            RelationalTypeMapping converted = mapping.Clone(converter: converter);
            Assert.IsType<OpenEdgeIntTypeMapping>(converted);
            ParameterExpression source = Expression.Parameter(typeof(DbDataReader), "reader");
            ConstantExpression ordinal = Expression.Constant(0);
            MethodInfo method = converted.GetDataReaderMethod();
            MethodCallExpression original = Expression.Call(source, method, ordinal);

            Assert.Same(original, converted.CustomizeDataReaderExpression(original));
        }
    }
}
