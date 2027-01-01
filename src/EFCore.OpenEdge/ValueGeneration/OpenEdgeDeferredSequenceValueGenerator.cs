#nullable enable

using Microsoft.EntityFrameworkCore.ChangeTracking;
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
}
