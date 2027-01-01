using System;
using EFCore.OpenEdge.SpecificationTests.Fixtures;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core PrimitiveCollectionsQuery specifications on OpenEdge.</summary>
public sealed class PrimitiveCollectionsQueryOpenEdgeTest(OpenEdgePrimitiveCollectionsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.PrimitiveCollectionsQueryRelationalTestBase<OpenEdgePrimitiveCollectionsQueryFixture>(fixture)
{
    /// <inheritdoc />
    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder, ParameterTranslationMode parameterizedCollectionMode)
        => optionsBuilder.ConfigureOpenEdge(provider => provider.UseParameterizedCollectionMode(parameterizedCollectionMode));

    /// <inheritdoc />
    protected override ContextFactory<TContext> CreateContextFactory<TContext>(
        Action<ModelBuilder>? onModelCreating = null,
        Action<DbContextOptionsBuilder>? onConfiguring = null,
        Func<IServiceCollection, IServiceCollection>? addServices = null,
        Action<ModelConfigurationBuilder>? configureConventions = null,
        Func<string, bool>? shouldLogCategory = null,
        Func<TestStore>? createTestStore = null,
        bool usePooling = true,
        bool useServiceProvider = true,
        bool skipValidation = false)
    {
        // The non-shared store uses the fixture's lookup installation but
        // builds its own model. Apply the same bounded JSON mapping there.
        return base.CreateContextFactory<TContext>(onModelCreating == null ? null : ConfigureModel, onConfiguring,
            addServices, configureConventions, shouldLogCategory, createTestStore, usePooling, useServiceProvider, skipValidation);

        void ConfigureModel(ModelBuilder builder)
        {
            onModelCreating?.Invoke(builder);
            OpenEdgeJsonStorage.Configure(builder);
        }
    }
}
