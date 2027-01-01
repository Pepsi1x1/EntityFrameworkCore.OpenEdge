using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Runs EF's complex type specifications with generic model configuration.</summary>
    public sealed class OpenEdgeGenericComplexTypeTest(OpenEdgeModelBuilderFixture fixture)
        : RelationalModelBuilderTest.RelationalComplexTypeTestBase(fixture), IClassFixture<OpenEdgeModelBuilderFixture>
    {
        /// <inheritdoc />
        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configureConventions = null)
            => new ModelBuilderTest.GenericTestModelBuilder(base.Fixture, configureConventions);
    }
}
