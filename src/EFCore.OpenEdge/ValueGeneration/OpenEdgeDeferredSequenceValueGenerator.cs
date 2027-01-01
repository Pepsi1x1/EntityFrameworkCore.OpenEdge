#nullable enable

using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace EntityFrameworkCore.OpenEdge.ValueGeneration;

/// <summary>Provides a tracking key until the sequence is evaluated immediately before an insert.</summary>
internal sealed class OpenEdgeDeferredSequenceValueGenerator(ValueGenerator temporary, ValueGenerator sequence)
    : ValueGenerator
{
    internal ValueGenerator Sequence { get; } = sequence;

    /// <inheritdoc />
    public override bool GeneratesTemporaryValues => true;

    /// <inheritdoc />
    protected override object? NextValue(EntityEntry entry)
        => temporary.Next(entry);

    /// <inheritdoc />
    public override ValueGenerator WithConverter(ValueConverter converter)
    {
        // Both the tracking value and the permanent sequence result must use the model key type.
        ValueGenerator trackingKey = temporary.WithConverter(converter);
        ValueGenerator permanentKey = this.Sequence.WithConverter(converter);
        return new OpenEdgeDeferredSequenceValueGenerator(trackingKey, permanentKey);
    }
}
