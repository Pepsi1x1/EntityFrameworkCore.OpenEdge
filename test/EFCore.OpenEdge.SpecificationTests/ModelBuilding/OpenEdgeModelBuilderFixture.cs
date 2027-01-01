using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Builds EF relational models with the OpenEdge provider's real conventions.</summary>
    public sealed class OpenEdgeModelBuilderFixture : RelationalModelBuilderTest.RelationalModelBuilderFixture
    {
        /// <inheritdoc />
        public override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;
    }
}
