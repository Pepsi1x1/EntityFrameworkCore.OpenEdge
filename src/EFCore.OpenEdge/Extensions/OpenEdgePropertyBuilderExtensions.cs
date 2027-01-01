#nullable enable

using System;
using System.Numerics;
using EntityFrameworkCore.OpenEdge.ValueGeneration;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures property value generation for OpenEdge.</summary>
    public static class OpenEdgePropertyBuilderExtensions
    {
        internal static readonly Func<IProperty, ITypeBase, ValueGenerator> SharedProcedureKeyFactory =
            new TemporaryNumberValueGeneratorFactory().Create;

        /// <summary>
        /// Uses a temporary numeric key until an insert procedure returns the permanent key.
        /// All concrete types in a TPC hierarchy must return values from the same key allocator,
        /// such as one OpenEdge sequence shared by every insert procedure.
        /// </summary>
        public static PropertyBuilder<TProperty> UseOpenEdgeSharedProcedureKey<TProperty>(
            this PropertyBuilder<TProperty> propertyBuilder)
            where TProperty : struct, INumber<TProperty>
        {
            ArgumentNullException.ThrowIfNull(propertyBuilder);
            return propertyBuilder.ValueGeneratedOnAdd().HasValueGenerator(SharedProcedureKeyFactory);
        }

        /// <summary>Uses an OpenEdge sequence for generated integer keys configured by a model convention.</summary>
        public static IConventionPropertyBuilder? UseOpenEdgeSequence(
            this IConventionPropertyBuilder propertyBuilder, string name, string schema, bool fromDataAnnotation = false)
        {
            ArgumentNullException.ThrowIfNull(propertyBuilder);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            Type type = propertyBuilder.Metadata.ClrType;
            Func<IProperty, ITypeBase, ValueGenerator>? factory = type switch
            {
                _ when type == typeof(int) => OpenEdgeSequenceValueGenerator<int>.CreateFactory(name, schema),
                _ when type == typeof(long) => OpenEdgeSequenceValueGenerator<long>.CreateFactory(name, schema),
                _ when type == typeof(short) => OpenEdgeSequenceValueGenerator<short>.CreateFactory(name, schema),
                _ => null
            };
            return factory == null ? null : propertyBuilder.HasValueGenerator(factory, fromDataAnnotation);
        }

        /// <summary>
        /// Gets a value from the specified OpenEdge sequence when an entity with an unset key is added.
        /// Keys configured to ignore or reject supplied values receive their permanent value during SaveChanges.
        /// Declare the sequence with <c>ModelBuilder.HasSequence</c> if EF should create it in migrations.
        /// </summary>
        /// <param name="propertyBuilder">The numeric property to generate.</param>
        /// <param name="name">The unqualified sequence name.</param>
        /// <param name="schema">The sequence owner. Defaults to the model's default schema.</param>
        /// <returns>The same builder for further configuration.</returns>
        public static PropertyBuilder<TProperty> UseOpenEdgeSequence<TProperty>(
            this PropertyBuilder<TProperty> propertyBuilder, string name, string? schema = null)
            where TProperty : struct, INumber<TProperty>
            => ConfigureSequence(propertyBuilder, name, schema, deferUntilSave: false);

        /// <summary>
        /// Tracks an unset primary key with a temporary value and obtains its permanent value
        /// from an OpenEdge sequence during SaveChanges. Explicit keys follow EF's before-save behavior.
        /// Declare the sequence with <c>ModelBuilder.HasSequence</c> if EF should create it in migrations.
        /// </summary>
        /// <param name="propertyBuilder">The numeric primary key property to generate.</param>
        /// <param name="name">The unqualified sequence name.</param>
        /// <param name="schema">The sequence owner. Defaults to the model's default schema.</param>
        /// <returns>The same builder for further configuration.</returns>
        public static PropertyBuilder<TProperty> UseOpenEdgeSequenceOnSave<TProperty>(
            this PropertyBuilder<TProperty> propertyBuilder, string name, string? schema = null)
            where TProperty : struct, INumber<TProperty>
            => ConfigureSequence(propertyBuilder, name, schema, deferUntilSave: true);

        private static PropertyBuilder<TProperty> ConfigureSequence<TProperty>(
            PropertyBuilder<TProperty> propertyBuilder, string name, string? schema, bool deferUntilSave)
            where TProperty : struct, INumber<TProperty>
        {
            ArgumentNullException.ThrowIfNull(propertyBuilder);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (schema != null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(schema);
            }

            Type type = typeof(TProperty);
            if (type != typeof(byte) && type != typeof(short) && type != typeof(int)
                && type != typeof(long) && type != typeof(decimal))
            {
                throw new ArgumentException("OpenEdge sequence properties must be byte, short, int, long or decimal.", nameof(propertyBuilder));
            }

            Func<IProperty, ITypeBase, ValueGenerator> factory =
                OpenEdgeSequenceValueGenerator<TProperty>.CreateFactory(name, schema, deferUntilSave);
            return propertyBuilder.ValueGeneratedOnAdd().HasValueGenerator(factory);
        }
    }
}
