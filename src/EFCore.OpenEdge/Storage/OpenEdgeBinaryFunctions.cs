using System;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Configures indexed reads from bounded binary columns using an OpenEdge SQL Java function.</summary>
public static class OpenEdgeBinaryFunctions
{
    /// <summary>The installed SQL function that reads a zero-based unsigned byte.</summary>
    public const string FUNCTION_NAME = "EF_BYTE_AT";

    internal const string ANNOTATION = "OpenEdge:ByteAccess";

    /// <summary>Enables byte access on a bounded VARBINARY property. Install the function under the table owner first.</summary>
    /// <param name="property">The binary property to configure.</param>
    /// <param name="maxLength">The column capacity in bytes.</param>
    /// <returns>The same property builder for further configuration.</returns>
    public static PropertyBuilder<byte[]> UseOpenEdgeByteAccess(this PropertyBuilder<byte[]> property, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLength, OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE);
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
}
