using System;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Configures reads and searches of bounded binary columns using OpenEdge SQL Java functions.</summary>
public static class OpenEdgeBinaryFunctions
{
    /// <summary>The installed SQL function that reads a zero-based unsigned byte.</summary>
    public const string FUNCTION_NAME = "EF_BYTE_AT";

    /// <summary>The installed SQL function that searches for a single unsigned byte.</summary>
    public const string CONTAINS_FUNCTION_NAME = "EF_BYTE_CONTAINS";

    internal const string ANNOTATION = "OpenEdge:ByteAccess";
    internal const string CONTAINS_ANNOTATION = "OpenEdge:ByteContains";

    /// <summary>Enables byte access on a bounded VARBINARY property. Install the function under the table owner first.</summary>
    /// <param name="property">The binary property to configure.</param>
    /// <param name="maxLength">The column capacity in bytes.</param>
    /// <returns>The same property builder for further configuration.</returns>
    public static PropertyBuilder<byte[]> UseOpenEdgeByteAccess(this PropertyBuilder<byte[]> property, int maxLength)
        => UseOpenEdgeByteAccess(property, maxLength, enableContains: false);

    /// <summary>Enables indexed byte reads and optionally byte searches on a bounded VARBINARY property.</summary>
    /// <param name="property">The binary property to configure.</param>
    /// <param name="maxLength">The column capacity in bytes.</param>
    /// <param name="enableContains">Enable searches after installing the additional byte search function.</param>
    /// <returns>The same property builder for further configuration.</returns>
    public static PropertyBuilder<byte[]> UseOpenEdgeByteAccess(this PropertyBuilder<byte[]> property, int maxLength, bool enableContains)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLength, OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE);
        property.Metadata[CONTAINS_ANNOTATION] = enableContains ? true : null;
        return property.HasMaxLength(maxLength).HasAnnotation(ANNOTATION, true);
    }

    /// <summary>Generates the DDL for a Java-enabled OpenEdge SQL broker.</summary>
    /// <param name="schema">The unquoted owner of the binary column.</param>
    /// <returns>A CREATE FUNCTION statement for execution as a single command.</returns>
    public static string CreateSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME);
        return $$"""
            CREATE FUNCTION {{function}} (binaryVal VARBINARY({{OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE}}), positionValue INTEGER)
            RETURN SMALLINT
            BEGIN
            if (positionValue < 0 || positionValue >= binaryVal.length) {
                throw new IllegalArgumentException("Byte position outside the binary value.");
            }
            return Byte.toUnsignedInt(binaryVal[positionValue]);
            END
            """;
    }

    /// <summary>Generates the DDL for removing the indexed byte function.</summary>
    /// <param name="schema">The unquoted owner of the binary column.</param>
    /// <returns>A DROP FUNCTION statement for execution as a single command.</returns>
    public static string DropSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME);
        return $"DROP FUNCTION {function}";
    }

    /// <summary>Generates the DDL for unsigned byte membership tests on a Java-enabled OpenEdge SQL broker.</summary>
    /// <param name="schema">The unquoted owner of the binary column.</param>
    /// <returns>A CREATE FUNCTION statement for execution as a single command.</returns>
    public static string CreateContainsSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, CONTAINS_FUNCTION_NAME);
        return $$"""
            CREATE FUNCTION {{function}} (binaryVal VARBINARY({{OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE}}), searchByte SMALLINT)
            RETURN SMALLINT
            BEGIN
            for (int i = 0; i < binaryVal.length; i++) {
                if (Byte.toUnsignedInt(binaryVal[i]) == searchByte) {
                    return 1;
                }
            }
            return 0;
            END
            """;
    }

    /// <summary>Generates the DDL for removing the byte search function.</summary>
    /// <param name="schema">The unquoted owner of the binary column.</param>
    /// <returns>A DROP FUNCTION statement for execution as a single command.</returns>
    public static string DropContainsSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, CONTAINS_FUNCTION_NAME);
        return $"DROP FUNCTION {function}";
    }
}
