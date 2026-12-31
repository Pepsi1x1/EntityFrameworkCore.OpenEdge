using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Isolates the test migration assembly from the commerce model.</summary>
    public sealed class MigrationContext(DbContextOptions<MigrationContext> options) : DbContext(options);
}
