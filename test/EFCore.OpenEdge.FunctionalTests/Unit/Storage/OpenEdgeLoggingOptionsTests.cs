using System.Data.Odbc;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks relational logging and warning defaults without opening a connection.</summary>
public sealed class OpenEdgeLoggingOptionsTests
{
    /// <summary>The options log reports relational settings and excludes connection details.</summary>
    [Fact]
    public void LogFragmentIncludesOptionsAndExcludesConnectionDetails()
    {
        DbContextOptions options = new DbContextOptionsBuilder()
            .UseOpenEdge("DSN=Offline;UID=PrivateUser")
            .ConfigureOpenEdge(provider => provider.CommandTimeout(41).MaxBatchSize(7))
            .Options;

        string fragment = options.Extensions.OfType<RelationalOptionsExtension>().Single().Info.LogFragment;
        Assert.Contains("CommandTimeout=41", fragment);
        Assert.Contains("MaxBatchSize=7", fragment);
        Assert.DoesNotContain("Offline", fragment);
        Assert.DoesNotContain("PrivateUser", fragment);
    }

    /// <summary>Relational validation defaults respect explicitly configured warnings for both connection overloads.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConfiguredWarningsTakePrecedenceOverRelationalDefaults(bool useExistingConnection)
    {
        using OdbcConnection connection = new OdbcConnection("DSN=Offline");
        DbContextOptionsBuilder builder = new DbContextOptionsBuilder().ConfigureWarnings(
            warnings => warnings.Log(RelationalEventId.IndexPropertiesMappedToNonOverlappingTables));
        if (useExistingConnection)
        {
            builder.UseOpenEdge(connection);
        }
        else
        {
            builder.UseOpenEdge(connection.ConnectionString);
        }

        WarningsConfiguration configuration = builder.Options.FindExtension<CoreOptionsExtension>()!.WarningsConfiguration;
        Assert.Equal(WarningBehavior.Throw, configuration.GetBehavior(RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables));
        Assert.Equal(WarningBehavior.Log, configuration.GetBehavior(RelationalEventId.IndexPropertiesMappedToNonOverlappingTables));
    }
}
