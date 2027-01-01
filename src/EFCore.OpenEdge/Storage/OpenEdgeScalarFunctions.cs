using System;
using System.Text.RegularExpressions;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Optional server functions for a Java-enabled OpenEdge SQL broker.</summary>
public static class OpenEdgeScalarFunctions
{
    private const string GUID_FUNCTION = "EF_NEW_GUID";
    private const string REGEX_FUNCTION = "EF_REGEX_MATCH";

    /// <summary>Maps Guid.NewGuid() to the installed random UUID function for this model.</summary>
    /// <param name="builder">The model being configured.</param>
    /// <param name="schema">The SQL owner under which the function is installed.</param>
    /// <returns>The same model builder.</returns>
    public static ModelBuilder UseOpenEdgeGuidGeneration(this ModelBuilder builder, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);
        OpenEdgeFunctionName.ValidateSchema(schema);
        builder.HasDbFunction(typeof(Guid).GetMethod(nameof(Guid.NewGuid), Type.EmptyTypes)!)
            .HasSchema(schema).HasName(GUID_FUNCTION).IsNullable(false);
        return builder;
    }

    /// <summary>
    /// Maps the two-string Regex.IsMatch overload to Java pattern matching. Only use trusted,
    /// bounded patterns and inputs. Java syntax differs from .NET and there is no match timeout.
    /// </summary>
    /// <param name="builder">The model being configured.</param>
    /// <param name="schema">The SQL owner under which the function is installed.</param>
    /// <returns>The same model builder.</returns>
    public static ModelBuilder UseOpenEdgeTrustedJavaRegex(this ModelBuilder builder, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);
        OpenEdgeFunctionName.ValidateSchema(schema);
        builder.HasDbFunction(typeof(Regex).GetMethod(nameof(Regex.IsMatch), [typeof(string), typeof(string)])!)
            .HasSchema(schema).HasName(REGEX_FUNCTION).IsNullable(false);
        return builder;
    }

    /// <summary>Generates one CREATE FUNCTION command for version 4 UUIDs.</summary>
    public static string CreateGuidSql(string schema)
    {
        string name = OpenEdgeFunctionName.Qualify(schema, GUID_FUNCTION);
        return $$"""
            CREATE FUNCTION {{name}} ()
            RETURN VARCHAR(36)
            BEGIN
            return java.util.UUID.randomUUID().toString();
            END
            """;
    }

    /// <summary>Generates one DROP FUNCTION command for the random UUID function.</summary>
    public static string DropGuidSql(string schema)
        => $"DROP FUNCTION {OpenEdgeFunctionName.Qualify(schema, GUID_FUNCTION)}";

    /// <summary>Generates one CREATE FUNCTION command for trusted Java regular expressions.</summary>
    public static string CreateRegexSql(string schema)
    {
        string name = OpenEdgeFunctionName.Qualify(schema, REGEX_FUNCTION);
        string type = $"VARCHAR({OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE})";
        return $$"""
            CREATE FUNCTION {{name}} (inputText {{type}}, expressionText {{type}})
            RETURN INTEGER
            BEGIN
            if (inputText == null || expressionText == null) return 0;
            if (java.util.regex.Pattern.compile(expressionText).matcher(inputText).find()) return 1;
            return 0;
            END
            """;
    }

    /// <summary>Generates one DROP FUNCTION command for the regular expression function.</summary>
    public static string DropRegexSql(string schema)
        => $"DROP FUNCTION {OpenEdgeFunctionName.Qualify(schema, REGEX_FUNCTION)}";
}
