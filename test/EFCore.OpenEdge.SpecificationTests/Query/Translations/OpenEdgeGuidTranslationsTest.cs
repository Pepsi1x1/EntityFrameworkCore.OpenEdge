using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.Translations;
using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's Guid translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeGuidTranslationsTest(OpenEdgeScalarFunctionsQueryFixture fixture)
        : GuidTranslationsTestBase<OpenEdgeScalarFunctionsQueryFixture>(fixture)
    {
        /// <summary>The server must generate fresh UUIDs for each row and every execution.</summary>
        [Fact]
        public async Task GeneratesFreshGuidsPerRowAndExecution()
        {
            await using BasicTypesContext context = base.Fixture.CreateContext();
            IQueryable<Guid> query = context.Set<BasicTypesEntity>().Select(row => Guid.NewGuid());
            Assert.Contains("EF_NEW_GUID", query.ToQueryString());
            Guid[] first = await query.ToArrayAsync(TestContext.Current.CancellationToken);
            Guid[] second = await query.ToArrayAsync(TestContext.Current.CancellationToken);
            Assert.True(first.Length > 1);
            Assert.Equal(first.Length, second.Length);
            Guid[] results = [.. first, .. second];
            Assert.All(results, id => Assert.Equal(4, id.Version));
            Assert.Equal(results.Length, results.Distinct().Count());
        }
    }
}
