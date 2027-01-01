#nullable enable

using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace EntityFrameworkCore.OpenEdge.ValueGeneration;

/// <summary>Builds sequence generators from metadata preserved in EF compiled models.</summary>
/// <typeparam name="TProperty">The numeric type of the generated value.</typeparam>
public sealed class OpenEdgeSequenceValueGeneratorFactory<TProperty> : ValueGeneratorFactory
    where TProperty : struct, INumber<TProperty>
{
    /// <inheritdoc />
    public override ValueGenerator Create(IProperty property, ITypeBase typeBase)
    {
        if (property[OpenEdgePropertyBuilderExtensions.SEQUENCE_NAME] is not string name)
        {
            throw new InvalidOperationException("Configure the sequence name with UseOpenEdgeSequence or UseOpenEdgeSequenceOnSave.");
        }

        bool deferUntilSave = property[OpenEdgePropertyBuilderExtensions.SEQUENCE_ON_SAVE] is true;
        bool isPrimaryKey = property.IsPrimaryKey();
        if (deferUntilSave && !isPrimaryKey)
        {
            throw new InvalidOperationException("UseOpenEdgeSequenceOnSave requires a primary key property.");
        }

        string? owner = property[OpenEdgePropertyBuilderExtensions.SEQUENCE_SCHEMA] as string
            ?? property.DeclaringType.Model.GetDefaultSchema();
        ValueGenerator generator = new OpenEdgeSequenceValueGenerator<TProperty>(name, owner);
        if (deferUntilSave || isPrimaryKey && property.GetBeforeSaveBehavior() != PropertySaveBehavior.Save)
        {
            // EF validates read-only keys before saving. A temporary key keeps Throw's
            // explicit-value check intact and avoids a wasted sequence value for Ignore.
            TemporaryNumberValueGeneratorFactory factory = new TemporaryNumberValueGeneratorFactory();
            ValueGenerator temporary = factory.Create(property, typeBase);
            generator = new OpenEdgeDeferredSequenceValueGenerator(temporary, generator);
        }

        if (property.ClrType == typeof(TProperty))
        {
            return generator;
        }

        // EF only applies converters to generators it selects by convention. A
        // registered factory must return values of the model's key type itself.
        ValueConverter? converter = property.GetValueConverter() ?? property.GetTypeMapping().Converter;
        return converter?.ProviderClrType == typeof(TProperty)
            ? generator.WithConverter(converter)
            : throw new InvalidOperationException("The sequence type must match the property or its value converter.");
    }
}
