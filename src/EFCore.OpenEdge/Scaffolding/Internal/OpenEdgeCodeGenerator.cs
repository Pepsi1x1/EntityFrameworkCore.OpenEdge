using System;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Scaffolding;

namespace EntityFrameworkCore.OpenEdge.Scaffolding.Internal
{
    /// <summary>
    /// Generates OpenEdge configuration for scaffolded contexts.
    /// </summary>
    public class OpenEdgeCodeGenerator : ProviderCodeGenerator
    {
        private static readonly MethodInfo UseOpenEdgeMethod = typeof(OpenEdgeDbContextOptionsBuilderExtensions)
            .GetMethod(nameof(OpenEdgeDbContextOptionsBuilderExtensions.UseOpenEdge),
                [typeof(DbContextOptionsBuilder), typeof(string), typeof(Action<DbContextOptionsBuilder>)])!;

        private static readonly MethodInfo ConfigureOpenEdgeMethod = typeof(OpenEdgeConnectionExtensions)
            .GetMethod(nameof(OpenEdgeConnectionExtensions.ConfigureOpenEdge),
                [typeof(DbContextOptionsBuilder), typeof(Action<OpenEdgeDbContextOptionsBuilder>)])!;

        /// <summary>
        /// Creates a generator for scaffolded context configuration.
        /// </summary>
        public OpenEdgeCodeGenerator(ProviderCodeGeneratorDependencies dependencies)
            : base(dependencies)
        {
        }

        /// <summary>
        /// Generates a UseOpenEdge call with an optional configuration delegate.
        /// </summary>
        public override MethodCallCodeFragment GenerateUseProvider(
            string connectionString,
            MethodCallCodeFragment providerOptions)
        {
            MethodCallCodeFragment useProvider = new MethodCallCodeFragment(UseOpenEdgeMethod, connectionString);
            if (providerOptions is null)
            {
                return useProvider;
            }

            NestedClosureCodeFragment configure = new NestedClosureCodeFragment("provider", providerOptions);
            return useProvider.Chain(ConfigureOpenEdgeMethod, configure);
        }
    }
}
