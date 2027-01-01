using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Connects EF Core's relational specification fixtures to OpenEdge.</summary>
    public sealed class OpenEdgeTestStoreFactory : RelationalTestStoreFactory
    {
        /// <summary>Gets the shared factory for the specification tests.</summary>
        public static OpenEdgeTestStoreFactory Instance { get; } = new OpenEdgeTestStoreFactory();

        private OpenEdgeTestStoreFactory()
        {
        }

        /// <inheritdoc />
        public override TestStore Create(string storeName)
            => new OpenEdgeTestStore(storeName, shared: false);

        /// <inheritdoc />
        public override TestStore GetOrCreate(string storeName)
            => new OpenEdgeTestStore(storeName, shared: true);

        /// <inheritdoc />
        public override IServiceCollection AddProviderServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddScoped<IConventionSetPlugin, OpenEdgeTestKeyConvention>();
            return serviceCollection.AddEntityFrameworkOpenEdge();
        }
    }
}
