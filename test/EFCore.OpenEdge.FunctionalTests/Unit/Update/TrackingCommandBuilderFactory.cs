using Microsoft.EntityFrameworkCore.Storage;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update;

/// <summary>Exposes the parameter bindings prepared by the provider without executing commands.</summary>
internal sealed class TrackingCommandBuilderFactory(RelationalCommandBuilderDependencies dependencies)
    : RelationalCommandBuilderFactory(dependencies)
{
    internal IRelationalCommandBuilder LastCreated { get; private set; }

    /// <inheritdoc />
    public override IRelationalCommandBuilder Create()
        => this.LastCreated = base.Create();
}
