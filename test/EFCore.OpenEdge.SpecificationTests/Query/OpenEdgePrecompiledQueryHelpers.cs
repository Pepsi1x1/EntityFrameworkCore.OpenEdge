using System.Collections.Generic;
using System.Data.Odbc;
using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Adds the OpenEdge provider and ODBC driver to EF's Roslyn compilation.</summary>
public sealed class OpenEdgePrecompiledQueryHelpers : PrecompiledQueryTestHelpers
{
    /// <summary>Gets the shared test compiler settings.</summary>
    public static OpenEdgePrecompiledQueryHelpers Instance { get; } = new OpenEdgePrecompiledQueryHelpers();

    protected override IEnumerable<MetadataReference> BuildProviderMetadataReferences()
    {
        yield return MetadataReference.CreateFromFile(typeof(OpenEdgeServiceCollectionExtensions).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(OdbcConnection).Assembly.Location);
    }
}
