using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Shared
{
    // All integration tests share the same tables, including tests that commit writes.
    [Collection("OpenEdge database")]
    public abstract class ECommerceTestBase : OpenEdgeTestBase
    {
        protected ECommerceTestBase()
        {
            TestDataSeeder.Reset(base.ConnectionString);
        }

        protected ECommerceTestContext CreateContext()
        {
            DbContextOptions<ECommerceTestContext> options = base.CreateOptionsBuilder<ECommerceTestContext>().Options;
            return new ECommerceTestContext(options);
        }
    }
}
