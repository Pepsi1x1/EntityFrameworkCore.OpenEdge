using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises the EF model and application seeding hooks on independent schemas.</summary>
public sealed class SeedingOpenEdgeTest : SeedingTestBase
{
    protected override TestStore TestStore { get; } = OpenEdgeTestStoreFactory.Instance.Create(nameof(SeedingOpenEdgeTest));

    protected override SeedingContext CreateContextWithEmptyDatabase(string testId)
        => new OpenEdgeSeedContext(testId);

    private sealed class OpenEdgeSeedContext(string testId) : SeedingContext(testId)
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            string connection = OpenEdgeTestDatabase.GetConnectionString();
            string owner = "EFSPEC_" + System.Guid.NewGuid().ToString("N")[..20];
            optionsBuilder.UseOpenEdge(connection, owner);
        }
    }
}
