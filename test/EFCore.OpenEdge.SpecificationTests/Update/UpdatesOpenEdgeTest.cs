using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Update;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Checks change ordering, identifiers and relational writes.</summary>
public sealed class UpdatesOpenEdgeTest(OpenEdgeUpdatesFixture fixture)
    : UpdatesRelationalTestBase<OpenEdgeUpdatesFixture>(fixture)
{
    /// <inheritdoc />
    public override void Identifiers_are_generated_correctly()
    {
        using DbContext context = base.CreateContext();
        const int LIMIT = 32;
        Assert.Equal(LIMIT, context.Model.GetMaxIdentifierLength());
        IRelationalModel model = context.Model.GetRelationalModel();
        Assert.Contains(model.Tables, table => table.Name.Length == LIMIT);
        foreach (ITable table in model.Tables)
        {
            Assert.InRange(table.Name.Length, 1, LIMIT);
            string[] columns = table.Columns.Select(column => column.Name).ToArray();
            Assert.Equal(columns.Length, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(columns, name => Assert.InRange(name.Length, 1, LIMIT));
            Assert.All(table.ForeignKeyConstraints, key => Assert.InRange(key.Name.Length, 1, LIMIT));
            Assert.All(table.Indexes, index => Assert.InRange(index.Name.Length, 1, LIMIT));
        }
    }
}
