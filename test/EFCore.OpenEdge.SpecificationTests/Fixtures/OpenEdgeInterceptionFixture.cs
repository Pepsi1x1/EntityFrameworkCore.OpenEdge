using System.Collections.Generic;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides a shared store and diagnostic listeners for interceptor tests.</summary>
public sealed class OpenEdgeInterceptionFixture : InterceptionTestBase.InterceptionFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
    protected override string StoreName => nameof(OpenEdgeInterceptionFixture);
    protected override bool ShouldSubscribeToDiagnosticListener => true;

    /// <inheritdoc />
    protected override IServiceCollection InjectInterceptors(
        IServiceCollection serviceCollection,
        IEnumerable<IInterceptor> injectedInterceptors)
        => base.InjectInterceptors(this.TestStoreFactory.AddProviderServices(serviceCollection), injectedInterceptors);
}
