using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using JsonFixture = Microsoft.EntityFrameworkCore.Query.Translations.JsonTranslationsRelationalTestBase<EFCore.OpenEdge.SpecificationTests.Query.Translations.OpenEdgeJsonTranslationsFixture>;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations;

/// <summary>Removes the optional null field from the compact EF seed document.</summary>
public sealed class OpenEdgeJsonTranslationsFixture
    : JsonFixture.JsonTranslationsQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => OpenEdgeJsonStorage.AddLookup(base.AddOptions(builder));

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        modelBuilder.Entity<JsonFixture.JsonTranslationsEntity>()
            .Property(entry => entry.JsonString)
            .HasMaxLength(OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH);
        OpenEdgeJsonStorage.Configure(modelBuilder);
    }

    /// <inheritdoc />
    protected override async Task SeedAsync(JsonFixture.JsonTranslationsQueryContext context)
    {
        JsonFixture.JsonTranslationsData data = new JsonFixture.JsonTranslationsData();
        context.AddRange(data.JsonTranslationsEntities);
        await context.SaveChangesAsync();

        // OpenEdge ODBC accepts a single statement per command. Use EF's original
        // entities and remove the null property from both documents of row four.
        IEntityType entity = context.Model.FindEntityType(typeof(JsonFixture.JsonTranslationsEntity))!;
        ISqlGenerationHelper helper = context.GetService<ISqlGenerationHelper>();
        string table = helper.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
        string key = helper.DelimitIdentifier(entity.FindProperty(nameof(JsonFixture.JsonTranslationsEntity.Id))!.GetColumnName());
        IComplexProperty complex = entity.FindComplexProperty(nameof(JsonFixture.JsonTranslationsEntity.JsonComplexType))!;
        INavigation owned = entity.FindNavigation(nameof(JsonFixture.JsonTranslationsEntity.JsonOwnedType))!;
        string[] columns = [complex.ComplexType.GetContainerColumnName()!, owned.TargetEntityType.GetContainerColumnName()!];
        foreach (string name in columns)
        {
            string column = helper.DelimitIdentifier(name);
            string replacement = this.RemoveJsonProperty(column, nameof(JsonFixture.JsonComplexType.OptionalInt));
            string command = $"UPDATE {table} SET {column} = {replacement} WHERE {key} = 4";
            await context.Database.ExecuteSqlRawAsync(command);
        }
    }

    /// <inheritdoc />
    protected override string RemoveJsonProperty(string column, string property)
    {
        string escapedProperty = property.Replace("'", "''");
        // EF serializes mapped properties in metadata order. Either member
        // of this two-field document can precede the other.
        string member = $"\"{escapedProperty}\":null";
        return $"REPLACE(REPLACE({column}, ',{member}', ''), '{member},', '')";
    }
}
