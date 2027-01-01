using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Runs EF's non relationship specifications with non-generic model configuration.</summary>
    public sealed class OpenEdgeNonGenericNonRelationshipTest(OpenEdgeModelBuilderFixture fixture)
        : RelationalModelBuilderTest.RelationalNonRelationshipTestBase(fixture), IClassFixture<OpenEdgeModelBuilderFixture>
    {
        /// <inheritdoc />
        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configureConventions = null)
            => new ModelBuilderTest.NonGenericTestModelBuilder(base.Fixture, configureConventions);
    }
}
