using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations;

/// <summary>Installs the optional UUID and trusted regex functions in an isolated test owner.</summary>
public sealed class OpenEdgeScalarFunctionsQueryFixture : OpenEdgeBasicTypesQueryFixture
{
    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeScalarFunctionsQueryFixture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        string owner = modelBuilder.Model.GetDefaultSchema()
            ?? throw new InvalidOperationException("The scalar functions require a dedicated schema.");
        modelBuilder.UseOpenEdgeGuidGeneration(owner).UseOpenEdgeTrustedJavaRegex(owner);
    }

    /// <inheritdoc />
    protected override async Task SeedAsync(BasicTypesContext context)
    {
        await OpenEdgeTestFunction.InstallAsync(context, OpenEdgeScalarFunctions.CreateGuidSql);
        await OpenEdgeTestFunction.InstallAsync(context, OpenEdgeScalarFunctions.CreateRegexSql);
        await base.SeedAsync(context);
    }
}
