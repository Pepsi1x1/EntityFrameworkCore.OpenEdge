using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Runs EF's many to many specifications with generic model configuration.</summary>
    public sealed class OpenEdgeGenericManyToManyTest(OpenEdgeModelBuilderFixture fixture)
        : RelationalModelBuilderTest.RelationalManyToManyTestBase(fixture), IClassFixture<OpenEdgeModelBuilderFixture>
    {
        /// <inheritdoc />
        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configureConventions = null)
            => new ModelBuilderTest.GenericTestModelBuilder(base.Fixture, configureConventions);
    }
}
