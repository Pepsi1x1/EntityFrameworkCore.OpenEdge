using System;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Diagnostics.Internal;
using EntityFrameworkCore.OpenEdge.Extensions;
using EntityFrameworkCore.OpenEdge.Infrastructure;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Verifies the version, provider name and options reported to EF logging.</summary>
public sealed class LoggingOpenEdgeTest : LoggingRelationalTestBase<OpenEdgeDbContextOptionsBuilder, OpenEdgeOptionsExtension>
{
    protected override string ProviderName => typeof(OpenEdgeDbContextOptionsBuilder).Assembly.GetName().Name!;
    protected override string ProviderVersion => typeof(OpenEdgeDbContextOptionsBuilder).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    protected override TestLogger CreateTestLogger() => new TestLogger<OpenEdgeLoggingDefinitions>();

    protected override DbContextOptionsBuilder CreateOptionsBuilder(IServiceCollection services,
        Action<RelationalDbContextOptionsBuilder<OpenEdgeDbContextOptionsBuilder, OpenEdgeOptionsExtension>>? relationalAction)
    {
        services.AddEntityFrameworkOpenEdge();
        ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        DbContextOptionsBuilder builder = new DbContextOptionsBuilder();
        // Keep the schema-less diagnostic models unqualified, using the connection's current schema.
        builder.UseInternalServiceProvider(provider).UseOpenEdge("DSN=LoggingOpenEdge", defaultSchema: string.Empty);
        if (relationalAction != null)
        {
            builder.ConfigureOpenEdge(relationalAction);
        }

        return builder;
    }
}
