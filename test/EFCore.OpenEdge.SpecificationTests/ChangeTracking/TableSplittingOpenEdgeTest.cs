using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.TransportationModel;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core TableSplitting specifications on OpenEdge.</summary>
public sealed class TableSplittingOpenEdgeTest(NonSharedFixture fixture, ITestOutputHelper output)
    : TableSplittingTestBase(fixture, output)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // The base model requests readback on insert and update. Supply the same
        // constant expression as EF's SQL Server fixture for both engine mappings.
        modelBuilder.Entity<Engine>().Property(engine => engine.Computed).HasComputedColumnSql("1", stored: true);
    }

    /// <summary>A generated value on a shared row must not create a missing engine.</summary>
    [Fact]
    public async Task ComputedValuePreservesOptionalEngineAsync()
    {
        await base.InitializeAsync(this.OnModelCreating, seed: false);
        await using TransportationContext context = base.CreateContext();
        Engine engine = new Engine { Description = "Electric" };
        context.Vehicles.AddRange(
            new PoweredVehicle { Name = "Ready", Operator = new Operator { Name = "Alex" }, Engine = engine },
            new PoweredVehicle { Name = "Pending", Operator = new Operator { Name = "Sam" } });

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await context.SaveChangesAsync(cancellationToken);
        Assert.Equal(1, engine.Computed);

        context.ChangeTracker.Clear();
        PoweredVehicle pending = await context.Set<PoweredVehicle>()
            .Include(vehicle => vehicle.Engine)
            .SingleAsync(vehicle => vehicle.Name == "Pending", cancellationToken);
        Assert.Null(pending.Engine);
    }
}
