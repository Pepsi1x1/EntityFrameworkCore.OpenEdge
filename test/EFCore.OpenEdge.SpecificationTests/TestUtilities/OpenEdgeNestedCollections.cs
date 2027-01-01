using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Persists nested primitive collections as JSON strings, including inside owned documents.</summary>
internal static class OpenEdgeNestedCollections
{
    internal static void Configure(ModelBuilder builder)
    {
        IMutableProperty[] properties = builder.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetDeclaredProperties()).ToArray();
        foreach (IMutableProperty property in properties)
        {
            Type? element = property.GetElementType()?.ClrType;
            if (element == null || element == typeof(string) || element == typeof(byte[])
                || !typeof(IEnumerable).IsAssignableFrom(element))
            {
                continue;
            }

            // EF's relational model validator does not accept a primitive collection of
            // collections. Use a scalar conversion and a structural snapshot for mutable arrays.
            IMutableTypeBase owner = property.DeclaringType;
            owner.RemoveProperty(property);
            IMutableProperty scalar = property.PropertyInfo is { } member
                ? owner.AddProperty(property.Name, property.ClrType, member)
                : owner.AddProperty(property.Name, property.ClrType);
            scalar.IsNullable = property.IsNullable;
            scalar.SetValueConverter(typeof(CollectionConverter<>).MakeGenericType(property.ClrType));
            scalar.SetValueComparer(typeof(CollectionComparer<>).MakeGenericType(property.ClrType));
        }
    }

    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        Converters = { new ReadOnlyCollectionConverterFactory() }
    };

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    private static T Deserialize<T>(string data) => JsonSerializer.Deserialize<T>(data, Options)!;

    private sealed class ReadOnlyCollectionConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert)
            => typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ReadOnlyCollection<>);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            Type converter = typeof(ReadOnlyCollectionConverter<>).MakeGenericType(typeToConvert.GenericTypeArguments);
            return (JsonConverter)Activator.CreateInstance(converter)!;
        }
    }

    private sealed class ReadOnlyCollectionConverter<T> : JsonConverter<ReadOnlyCollection<T>>
    {
        public override ReadOnlyCollection<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => JsonSerializer.Deserialize<List<T>>(ref reader, options)!.AsReadOnly();

        public override void Write(Utf8JsonWriter writer, ReadOnlyCollection<T> value, JsonSerializerOptions options)
            => JsonSerializer.Serialize<IList<T>>(writer, value, options);
    }

    private sealed class CollectionConverter<T> : ValueConverter<T, string>
    {
        public CollectionConverter()
            : base(value => Serialize(value), data => Deserialize<T>(data))
        {
        }
    }

    private sealed class CollectionComparer<T> : ValueComparer<T>
    {
        public CollectionComparer()
            : base((left, right) => Serialize(left) == Serialize(right),
                value => Serialize(value).GetHashCode(StringComparison.Ordinal),
                value => Deserialize<T>(Serialize(value)))
        {
        }
    }
}
