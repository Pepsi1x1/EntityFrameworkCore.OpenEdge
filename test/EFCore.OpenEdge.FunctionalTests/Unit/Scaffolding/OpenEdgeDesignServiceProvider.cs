using System;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Scaffolding
{
    /// <summary>
    /// Loads provider services through the same assembly attribute used by EF tooling.
    /// </summary>
    internal static class OpenEdgeDesignServiceProvider
    {
        internal static ServiceProvider Create()
        {
            Assembly provider = typeof(OpenEdgeDbContextOptionsBuilderExtensions).Assembly;
            DesignTimeProviderServicesAttribute attribute = provider.GetCustomAttribute<DesignTimeProviderServicesAttribute>();
            Type type = provider.GetType(attribute.TypeName, throwOnError: true);
            IDesignTimeServices design = (IDesignTimeServices)Activator.CreateInstance(type);
            ServiceCollection services = new ServiceCollection();
            design.ConfigureDesignTimeServices(services);
            return services.BuildServiceProvider();
        }
    }
}
