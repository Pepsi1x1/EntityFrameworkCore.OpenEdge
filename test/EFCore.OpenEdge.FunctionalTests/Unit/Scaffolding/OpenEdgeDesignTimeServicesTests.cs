using System;
using EntityFrameworkCore.OpenEdge.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Scaffolding
{
    /// <summary>
    /// Exercises the EF design-time registrations without starting a database.
    /// </summary>
    public sealed class OpenEdgeDesignTimeServicesTests
    {
        /// <summary>
        /// The default scaffolded call needs only a connection string.
        /// </summary>
        [Fact]
        public void DesignServicesResolveFactoryAndGenerateUseOpenEdge()
        {
            using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
            IDatabaseModelFactory factory = services.GetRequiredService<IDatabaseModelFactory>();
            IProviderConfigurationCodeGenerator generator = services.GetRequiredService<IProviderConfigurationCodeGenerator>();

            MethodCallCodeFragment call = generator.GenerateUseProvider("DSN=Scaffold");

            Assert.Same(typeof(OpenEdgeDbContextOptionsBuilderExtensions).Assembly, factory.GetType().Assembly);
            Assert.Equal(nameof(OpenEdgeDbContextOptionsBuilderExtensions.UseOpenEdge), call.Method);
            Assert.Equal("DSN=Scaffold", Assert.Single(call.Arguments));
            Assert.Null(call.ChainedCall);
        }

        /// <summary>
        /// Provider plugins must receive a configuration delegate when options are supplied.
        /// </summary>
        [Fact]
        public void ProviderOptionsGenerateConfigurationDelegate()
        {
            using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
            IProviderConfigurationCodeGenerator generator = services.GetRequiredService<IProviderConfigurationCodeGenerator>();
            MethodCallCodeFragment options = new MethodCallCodeFragment(nameof(OpenEdgeDbContextOptionsBuilder.CommandTimeout), 42);

            MethodCallCodeFragment call = generator.GenerateUseProvider("DSN=Scaffold", options);

            Assert.Equal("DSN=Scaffold", Assert.Single(call.Arguments));
            MethodCallCodeFragment configure = call.ChainedCall;
            Assert.Equal(nameof(OpenEdgeConnectionExtensions.ConfigureOpenEdge), configure.Method);
            object argument = Assert.Single(configure.Arguments);
            NestedClosureCodeFragment closure = Assert.IsType<NestedClosureCodeFragment>(argument);
            Assert.Same(options, Assert.Single(closure.MethodCalls));
            Assert.Equal(typeof(Action<OpenEdgeDbContextOptionsBuilder>), configure.MethodInfo.GetParameters()[1].ParameterType);
        }
    }
}
