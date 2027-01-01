using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Update;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Runs the EF Core StoreValueGeneration specifications on OpenEdge.</summary>
public sealed class StoreValueGenerationOpenEdgeTest(OpenEdgeStoreValueGenerationFixture fixture)
    : StoreValueGenerationTestBase<OpenEdgeStoreValueGenerationFixture>(fixture)
{
    /// <inheritdoc />
    protected override bool ShouldCreateImplicitTransaction(
        EntityState firstOperationType, EntityState? secondOperationType, GeneratedValues generatedValues, bool withSameEntityType)
        => this.ShouldExecuteInNumberOfCommands(firstOperationType, secondOperationType, generatedValues, withSameEntityType) > 1;

    /// <inheritdoc />
    protected override int ShouldExecuteInNumberOfCommands(
        EntityState firstOperationType, EntityState? secondOperationType, GeneratedValues generatedValues, bool withSameEntityType)
    {
        // The driver executes one DML command at a time. Store-generated values
        // require a subsequent SELECT within the same transaction.
        int first = CommandCount(firstOperationType, generatedValues);
        return secondOperationType is EntityState second ? first + CommandCount(second, generatedValues) : first;
    }

    private static int CommandCount(EntityState state, GeneratedValues generatedValues)
        => state == EntityState.Deleted || generatedValues == GeneratedValues.None ? 1 : 2;
}
