namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Runs the EF Core RelationalCompliance specifications on OpenEdge.</summary>
public sealed class RelationalComplianceOpenEdgeTest
    : Microsoft.EntityFrameworkCore.RelationalComplianceTestBase
{
    protected override System.Reflection.Assembly TargetAssembly => typeof(RelationalComplianceOpenEdgeTest).Assembly;
}
