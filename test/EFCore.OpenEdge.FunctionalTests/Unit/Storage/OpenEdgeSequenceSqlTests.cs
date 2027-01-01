using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Update;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks that sequence DDL and reads resolve the same owner.</summary>
public sealed class OpenEdgeSequenceSqlTests
{
    /// <summary>Only omitted owners use PUB, even when the connection's table schema differs.</summary>
    [Theory]
    [InlineData(null, "PUB")]
    [InlineData("Other", "Other")]
    public void SequenceCommandsPreserveExplicitOwners(string schema, string expected)
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline", "Tables").Options;
        using DbContext context = new DbContext(options);
        IMigrationsSqlGenerator migrations = context.GetService<IMigrationsSqlGenerator>();
        IUpdateSqlGenerator updates = context.GetService<IUpdateSqlGenerator>();
        const string SEQUENCE = "Order\"Id";
        string identifier = $"\"{expected}\".\"Order\"\"Id\"";

        CreateSequenceOperation create = new CreateSequenceOperation { Name = SEQUENCE, Schema = schema };
        AlterSequenceOperation alter = new AlterSequenceOperation { Name = SEQUENCE, Schema = schema, IncrementBy = 2 };
        DropSequenceOperation drop = new DropSequenceOperation { Name = SEQUENCE, Schema = schema };
        Assert.Collection(migrations.Generate([create, alter, drop]),
            command => Assert.StartsWith($"CREATE SEQUENCE {identifier} START WITH 0, INCREMENT BY 1", command.CommandText),
            command => Assert.StartsWith($"ALTER SEQUENCE {identifier} SET INCREMENT BY 2", command.CommandText),
            command => Assert.Equal($"DROP SEQUENCE {identifier}", command.CommandText.Trim()));
        Assert.Equal($"SELECT {identifier}.NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE",
            updates.GenerateNextSequenceValueOperation(SEQUENCE, schema));
    }

    /// <summary>A manual restart uses the model's actual increment without changing its initial value.</summary>
    [Theory]
    [InlineData(null, "PUB")]
    [InlineData("Other", "Other")]
    public void RestartUsesTheDeclaredIncrement(string schema, string expected)
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline", "Tables").Options;
        using DbContext context = new DbContext(options);
        IMigrationsSqlGenerator migrations = context.GetService<IMigrationsSqlGenerator>();
        ModelBuilder builder = new ModelBuilder();
        builder.HasSequence<int>("Ids", schema).StartsAt(5).IncrementsBy(2);
        RestartSequenceOperation restart = new RestartSequenceOperation { Name = "Ids", Schema = schema, StartValue = 13 };

        MigrationCommand command = Assert.Single(migrations.Generate([restart], builder.FinalizeModel()));
        Assert.Equal($"ALTER SEQUENCE \"{expected}\".\"Ids\" SET CURRVAL 11", command.CommandText.Trim());
    }

    /// <summary>Changing a model's initial value updates both OpenEdge's metadata and its next allocation.</summary>
    [Fact]
    public void ChangingTheDeclaredStartUpdatesTheSeedAndCounter()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        using DbContext context = new DbContext(options);
        IMigrationsSqlGenerator migrations = context.GetService<IMigrationsSqlGenerator>();
        ModelBuilder builder = new ModelBuilder();
        builder.HasSequence<int>("Ids").StartsAt(-3).IncrementsBy(2).HasMin(-5);
        RestartSequenceOperation restart = new RestartSequenceOperation { Name = "Ids", StartValue = -3 };

        Assert.Collection(migrations.Generate([restart], builder.FinalizeModel()),
            command => Assert.Equal("ALTER SEQUENCE \"PUB\".\"Ids\" SET START WITH -5", command.CommandText.Trim()),
            command => Assert.Equal("ALTER SEQUENCE \"PUB\".\"Ids\" SET CURRVAL -5", command.CommandText.Trim()));
    }
}
