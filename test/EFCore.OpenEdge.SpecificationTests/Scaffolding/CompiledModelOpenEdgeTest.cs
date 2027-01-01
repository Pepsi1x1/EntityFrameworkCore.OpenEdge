using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Scaffolding;

/// <summary>Runs the EF Core CompiledModel specifications on OpenEdge.</summary>
public sealed class CompiledModelOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Scaffolding.CompiledModelRelationalTestBase(fixture)
{
    private CompiledModelPrincipalTable? principal;

    protected override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
    {
        IServiceCollection services = base.AddServices(serviceCollection);
        services.AddScoped<IConventionSetPlugin, StoreSchemaConvention>();
        if (this.principal != null)
        {
            services.AddSingleton<IOpenEdgeStoreCleanup>(this.principal);
            services.AddSingleton<IInterceptor>(this.principal);
        }

        return services;
    }

    /// <inheritdoc />
    protected override async Task TestBigModel(bool forNativeAot, [CallerMemberName] string testName = "")
    {
        this.principal = new CompiledModelPrincipalTable();
        try
        {
            await base.TestBigModel(forNativeAot, testName);
        }
        finally
        {
            if (this.principal.Created)
            {
                this.principal.Remove((OpenEdgeTestStore)base.NonSharedTestStore);
            }
        }
    }

    /// <inheritdoc />
    protected override BuildSource AddReferences(BuildSource build, [CallerFilePath] string filePath = "")
    {
        base.AddReferences(build, filePath);
        build.References.Add(BuildReference.ByName("EntityFrameworkCore.OpenEdge"));
        return build;
    }

    private sealed class StoreSchemaConvention : IConventionSetPlugin, IModelFinalizingConvention
    {
        public ConventionSet ModifyConventions(ConventionSet conventionSet)
        {
            conventionSet.ModelFinalizingConventions.Add(this);
            return conventionSet;
        }

        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            // The generated owner scopes sequences and SET SCHEMA already scopes SQL.
            // Only explicitly mapped schemas belong in the compiled model's metadata.
            if (modelBuilder.Metadata.GetDefaultSchema()?.StartsWith("EFSPEC_", StringComparison.Ordinal) == true)
            {
                ((IMutableModel)modelBuilder.Metadata).SetDefaultSchema(null);
            }
        }
    }
}
