#nullable enable

using System;
using System.Numerics;
using EntityFrameworkCore.OpenEdge.ValueGeneration;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures property value generation for OpenEdge.</summary>
    public static class OpenEdgePropertyBuilderExtensions
    {
        /// <summary>
        /// Gets a value from the specified OpenEdge sequence when an entity with an unset key is added.
        /// Declare the sequence with <c>ModelBuilder.HasSequence</c> if EF should create it in migrations.
        /// </summary>
        /// <param name="propertyBuilder">The numeric property to generate.</param>
        /// <param name="name">The unqualified sequence name.</param>
        /// <param name="schema">The sequence owner. Defaults to the model's default schema.</param>
        /// <returns>The same builder for further configuration.</returns>
        public static PropertyBuilder<TProperty> UseOpenEdgeSequence<TProperty>(
            this PropertyBuilder<TProperty> propertyBuilder, string name, string? schema = null)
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

            return propertyBuilder.ValueGeneratedOnAdd().HasValueGenerator(
                (property, _) => new OpenEdgeSequenceValueGenerator<TProperty>(
                    name, schema ?? property.DeclaringType.Model.GetDefaultSchema()));
        }
    }
}
