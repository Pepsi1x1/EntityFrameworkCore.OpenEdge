using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Checks changing relational connection strings at runtime.</summary>
public sealed class TwoDatabasesOpenEdgeTest(OpenEdgeTwoStoresFixture fixture)
    : TwoDatabasesTestBase(fixture), IClassFixture<OpenEdgeTwoStoresFixture>
{
    protected override string DummyConnectionString => "DSN=OpenEdgeUnused";

    protected override DbContextOptionsBuilder CreateTestOptions(DbContextOptionsBuilder optionsBuilder,
        bool withConnectionString = false, bool withNullConnectionString = false)
        => optionsBuilder.UseOpenEdge(withConnectionString && !withNullConnectionString ? this.DummyConnectionString : (string)null!);

    protected override TwoDatabasesWithDataContext CreateBackingContext(string databaseName)
    {
        TestStore store = OpenEdgeTestStoreFactory.Instance.GetOrCreate(databaseName);
        DbContextOptions options = ((OpenEdgeTwoStoresFixture)base.Fixture).CreateOptions(store);
        return new TwoDatabasesWithDataContext(options);
    }
}
