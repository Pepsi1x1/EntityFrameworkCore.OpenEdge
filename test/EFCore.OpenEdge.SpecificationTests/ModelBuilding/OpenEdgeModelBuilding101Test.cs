using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ModelBuilding
{
    /// <summary>Compares the relational models and creation scripts in EF's mapping examples.</summary>
    public sealed class OpenEdgeModelBuilding101Test : ModelBuilding101RelationalTestBase
    {
        /// <inheritdoc />
        protected override DbContextOptionsBuilder ConfigureContext(DbContextOptionsBuilder optionsBuilder)
            => OpenEdgeTestHelpers.Instance.UseProviderOptions(optionsBuilder);
    }
}
