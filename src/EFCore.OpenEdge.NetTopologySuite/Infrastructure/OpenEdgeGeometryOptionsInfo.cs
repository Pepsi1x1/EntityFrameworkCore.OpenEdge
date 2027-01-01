using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Infrastructure;

internal sealed class OpenEdgeGeometryOptionsInfo(OpenEdgeGeometryOptionsExtension extension)
    : DbContextOptionsExtensionInfo(extension)
{
    public override bool IsDatabaseProvider => false;

    public override string LogFragment => "OpenEdgeNetTopologySuite ";

    public override int GetServiceProviderHashCode() => 0;

    public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
        => other is OpenEdgeGeometryOptionsInfo;

    public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        => debugInfo["OpenEdge:NetTopologySuite"] = "1";
}
