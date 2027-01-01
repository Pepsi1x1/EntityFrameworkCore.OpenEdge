#nullable enable

using System;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace EntityFrameworkCore.OpenEdge.ValueGeneration
{
    internal sealed class OpenEdgeSequenceValueGenerator<TProperty>(string name, string? schema)
        : ValueGenerator<TProperty> where TProperty : struct, INumber<TProperty>
    {
        internal static Func<IProperty, ITypeBase, ValueGenerator> CreateFactory(string name, string? schema, bool deferUntilSave = false)
            => (property, typeBase) =>
            {
                bool isPrimaryKey = property.IsPrimaryKey();
                if (deferUntilSave && !isPrimaryKey)
                {
                    throw new InvalidOperationException("UseOpenEdgeSequenceOnSave requires a primary key property.");
                }

                string? owner = schema ?? property.DeclaringType.Model.GetDefaultSchema();
                OpenEdgeSequenceValueGenerator<TProperty> sequence = new OpenEdgeSequenceValueGenerator<TProperty>(name, owner);
                if (!deferUntilSave && (!isPrimaryKey || property.GetBeforeSaveBehavior() == PropertySaveBehavior.Save))
                {
                    return sequence;
                }

                // EF validates read-only keys before saving. A temporary key keeps Throw's
                // explicit-value check intact and avoids a wasted sequence value for Ignore.
                TemporaryNumberValueGeneratorFactory factory = new TemporaryNumberValueGeneratorFactory();
                ValueGenerator temporary = factory.Create(property, typeBase);
                return new OpenEdgeDeferredSequenceValueGenerator(temporary, sequence);
            };

        /// <inheritdoc />
        public override bool GeneratesTemporaryValues => false;

        /// <inheritdoc />
        public override TProperty Next(EntityEntry entry)
        {
            IRelationalCommand command = this.CreateCommand(entry.Context, out RelationalCommandParameterObject parameters);
            object? value = command.ExecuteScalar(parameters);
            return ConvertValue(value);
        }

        /// <inheritdoc />
        public override async ValueTask<TProperty> NextAsync(EntityEntry entry, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IRelationalCommand command = this.CreateCommand(entry.Context, out RelationalCommandParameterObject parameters);
            object? value = await command.ExecuteScalarAsync(parameters, cancellationToken).ConfigureAwait(false);
            return ConvertValue(value);
        }

        private IRelationalCommand CreateCommand(DbContext context, out RelationalCommandParameterObject parameters)
        {
            // EF caches generators across contexts. Resolve the current transaction and logger for each call.
            IRelationalConnection connection = context.GetService<IRelationalConnection>();
            IRelationalCommandDiagnosticsLogger logger = context.GetService<IRelationalCommandDiagnosticsLogger>();
            parameters = new RelationalCommandParameterObject(connection, null, null, context, logger, CommandSource.ValueGenerator);

            IUpdateSqlGenerator generator = context.GetService<IUpdateSqlGenerator>();
            string sql = generator.GenerateNextSequenceValueOperation(name, schema);
            IRawSqlCommandBuilder builder = context.GetService<IRawSqlCommandBuilder>();
            return builder.Build(sql);
        }

        private static TProperty ConvertValue(object? value)
        {
            if (value is null or DBNull)
            {
                throw new InvalidOperationException("OpenEdge did not return a sequence value.");
            }

            long number = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return TProperty.CreateChecked(number);
        }
    }
}
