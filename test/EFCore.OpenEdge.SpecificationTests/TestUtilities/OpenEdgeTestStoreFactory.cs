using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Connects EF Core's relational specification fixtures to OpenEdge.</summary>
    public sealed class OpenEdgeTestStoreFactory : RelationalTestStoreFactory
    {
        private readonly bool openSharedOnDemand;

        /// <summary>Gets the shared factory for the specification tests.</summary>
        public static OpenEdgeTestStoreFactory Instance { get; } = new OpenEdgeTestStoreFactory(openSharedOnDemand: false);

        /// <summary>Releases the shared session between queries while the fixture builds independent models.</summary>
        internal static OpenEdgeTestStoreFactory OpenOnDemand { get; } = new OpenEdgeTestStoreFactory(openSharedOnDemand: true);

        private OpenEdgeTestStoreFactory(bool openSharedOnDemand)
        {
            this.openSharedOnDemand = openSharedOnDemand;
        }

        /// <inheritdoc />
        public override TestStore Create(string storeName)
            => new OpenEdgeTestStore(storeName, shared: false);

        /// <inheritdoc />
        public override TestStore GetOrCreate(string storeName)
            => new OpenEdgeTestStore(storeName, shared: true, openOnDemand: this.openSharedOnDemand);

        /// <inheritdoc />
        public override IServiceCollection AddProviderServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddScoped<IConventionSetPlugin, OpenEdgeTestKeyConvention>();
            return serviceCollection.AddEntityFrameworkOpenEdge();
        }
    }
}
