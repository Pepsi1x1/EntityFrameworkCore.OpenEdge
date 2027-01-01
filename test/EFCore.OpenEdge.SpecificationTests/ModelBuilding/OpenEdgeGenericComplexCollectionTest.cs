using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Runs EF's complex collection specifications with generic model configuration.</summary>
    public sealed class OpenEdgeGenericComplexCollectionTest(OpenEdgeModelBuilderFixture fixture)
        : RelationalModelBuilderTest.RelationalComplexCollectionTestBase(fixture), IClassFixture<OpenEdgeModelBuilderFixture>
    {
        /// <inheritdoc />
        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configureConventions = null)
            => new ModelBuilderTest.GenericTestModelBuilder(base.Fixture, configureConventions);
    }
}
