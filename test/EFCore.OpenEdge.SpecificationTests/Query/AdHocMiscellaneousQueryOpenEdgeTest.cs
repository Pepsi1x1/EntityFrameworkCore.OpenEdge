using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Exercises isolated ad hoc models and the three-status grouping fixture.</summary>
public sealed class AdHocMiscellaneousQueryOpenEdgeTest(NonSharedFixture fixture)
    : AdHocMiscellaneousQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder, ParameterTranslationMode parameterizedCollectionMode)
        => optionsBuilder.ConfigureOpenEdge(provider => provider.UseParameterizedCollectionMode(parameterizedCollectionMode));

    protected override async Task Seed2951(Context2951 context)
    {
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE ZeroKey (Id INTEGER)");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO ZeroKey (Id) VALUES (NULL)");
    }

    protected override async Task Seed30915(Context30915 context)
    {
        string[] names = ["Active", "NoRequests", "Busy"];
        for (int index = 0; index < names.Length; index++)
        {
            context.Statuses.Add(new Context30915.PickupStatus30915 { PickupStatusId = index + 1, Name = names[index] });
        }

        (int Status, int? Priority)[] requests = [(1, 5), (1, null), (3, 7)];
        int id = 1;
        foreach ((int status, int? priority) in requests)
        {
            context.Requests.Add(new Context30915.PickupRequest30915 { Id = id++, PickupStatusId = status, Priority = priority });
        }

        await context.SaveChangesAsync();
    }
}
