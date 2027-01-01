using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata
{
    /// <summary>Checks the final delete behavior for one-to-one relationships that share a primary key.</summary>
    public sealed class OpenEdgeDeleteConventionTests
    {
        /// <summary>Only implicit cascades across separate rows require client-side enforcement.</summary>
        [Theory]
        [InlineData("Shared", DeleteBehavior.Cascade)]
        [InlineData("Separate", DeleteBehavior.ClientCascade)]
        [InlineData("Configured", DeleteBehavior.Cascade)]
        public void DeleteBehaviorReflectsFinalTableMapping(string name, DeleteBehavior expected)
        {
            using DeleteConventionContext context = new DeleteConventionContext();
            IEntityType entity = context.Model.FindEntityType(name);
            IForeignKey relationship = Assert.Single(entity.GetForeignKeys());

            Assert.Equal(expected, relationship.DeleteBehavior);
        }
    }
}
