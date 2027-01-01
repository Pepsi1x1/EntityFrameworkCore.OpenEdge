using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the StoreGeneratedFixup model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeStoreGeneratedFixupFixture : Microsoft.EntityFrameworkCore.StoreGeneratedFixupRelationalTestBase<OpenEdgeStoreGeneratedFixupFixture>.StoreGeneratedFixupRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        // EF explicitly names the shared TPH constraint with 34 characters. Keep both
        // relationships on one constraint within OpenEdge's 32-character identifier limit.
        foreach (IMutableEntityType type in modelBuilder.Model.GetEntityTypes())
        {
            foreach (IMutableForeignKey foreignKey in type.GetDeclaredForeignKeys())
            {
                if (foreignKey.GetConstraintName() == "FK_GameEntity_Level_GameId_LevelId")
                {
                    foreignKey.SetConstraintName("FK_GameEntity_Level");
                }
            }
        }
    }
}
