using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Types
{
    /// <summary>Runs EF Core's CompositeKeyEndToEnd specification against OpenEdge.</summary>
    public sealed class CompositeKeyEndToEndOpenEdgeTest(CompositeKeyEndToEndOpenEdgeTest.CompositeKeyEndToEndOpenEdgeFixture fixture)
        : CompositeKeyEndToEndTestBase<CompositeKeyEndToEndOpenEdgeTest.CompositeKeyEndToEndOpenEdgeFixture>(fixture)
    {
        /// <summary>Configures the OpenEdge test database for this specification.</summary>
        public sealed class CompositeKeyEndToEndOpenEdgeFixture : CompositeKeyEndToEndFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                base.OnModelCreating(modelBuilder, context);
                const string SEQUENCE = "EFSPEC_UNICORN_KEY";
                modelBuilder.HasSequence<int>(SEQUENCE, "PUB");
                modelBuilder.Entity<Unicorn>().Property(entity => entity.Id1).UseOpenEdgeSequence(SEQUENCE, "PUB");
            }
        }
    }
}
