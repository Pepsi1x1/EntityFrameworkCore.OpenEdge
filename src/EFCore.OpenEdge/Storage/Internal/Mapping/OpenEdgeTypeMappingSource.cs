using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Resolves OpenEdge SQL mappings and the corresponding EF Core JSON representations.</summary>
    public class OpenEdgeTypeMappingSource : RelationalTypeMappingSource
    {
        internal const int VARCHAR_MAX_SIZE = 31995;
        internal const int DEFAULT_INDEX_SIZE = 255;
        internal const int LOB_MAX_SIZE = 1073741823;

        /**
         * DbType is a .NET enumeration that represents database data types in a provider-agnostic way.
         * It's used by ADO.NET - a modern data access model - (which EF Core uses under the hood)
         * to create database parameters and handle data conversion. When EF Core generates SQL and creates parameters,
         * it needs to tell the underlying ADO.NET provider what type of parameter it is.
         *
         *  // When EF Core generates SQL like this:
         *   SELECT * FROM Customers WHERE Age > @p0
         *
         *   // It needs to create an ADO.NET parameter:
         *  var parameter = command.CreateParameter();
         *  parameter.ParameterName = "@p0";
         *  parameter.Value = 25;
         *  parameter.DbType = DbType.Int32; // ← This tells ADO.NET how to handle the parameter
         *
         * Then the underlying provider (in this case ODBC) will:
         *  a) Format the parameter value correctly for the database
         *  b) Set the appropriate native database type
         *  c) Handle data conversion between .NET and the database
         */
        
        /*
         * Essentially, EF Core is the one calling type mapping methods, forming EF Core → ADO.NET → ODBC chain.
         *
         * When executing this query:
         *   var customer = context.Customers.Find(42);
         * 
         * EF Core:
         *   1) Calls FindMapping(typeof(int)) to get IntTypeMapping
         *   2) Uses mapping.DbType (DbType.Int32) to create parameter
         *   3) ADO.NET creates OdbcParameter with correct OdbcType
         *   4) ODBC driver sends properly formatted value to OpenEdge
         */
        private readonly OpenEdgeTimestampTypeMapping _timeStamp = OpenEdgeTimestampTypeMapping.Default;
        private readonly OpenEdgeTimestampTimezoneTypeMapping _timestampTimezone = OpenEdgeTimestampTimezoneTypeMapping.Default;
        private readonly OpenEdgeTimeTypeMapping _time = OpenEdgeTimeTypeMapping.Default;
        private readonly OpenEdgeDateOnlyTypeMapping _dateOnly = OpenEdgeDateOnlyTypeMapping.Default;

        private readonly OpenEdgeBoolTypeMapping _boolean = OpenEdgeBoolTypeMapping.Default;
        private readonly ShortTypeMapping _smallint = new ShortTypeMapping("smallint", DbType.Int16);
        private readonly OpenEdgeIntTypeMapping _integer = OpenEdgeIntTypeMapping.Default;
        private readonly LongTypeMapping _bigint = new LongTypeMapping("bigint");

        private readonly StringTypeMapping _char = new StringTypeMapping("char", DbType.String);
        private readonly StringTypeMapping _varchar = new StringTypeMapping("varchar", DbType.AnsiString);

        private readonly OpenEdgeBinaryTypeMapping _binary = new OpenEdgeBinaryTypeMapping("binary");
        private readonly OpenEdgeBinaryTypeMapping _blob = new OpenEdgeBinaryTypeMapping("blob");
        private readonly OpenEdgeJsonTypeMapping _json = OpenEdgeJsonTypeMapping.Default;
        private readonly StringTypeMapping _clob = new StringTypeMapping("clob", DbType.AnsiString);

        private readonly FloatTypeMapping _float = new FloatTypeMapping("real");
        private readonly DoubleTypeMapping _double = new DoubleTypeMapping("double precision");
        private readonly DecimalTypeMapping _decimal = new DecimalTypeMapping("decimal");

        private readonly Dictionary<string, RelationalTypeMapping> _storeTypeMappings;
        private readonly Dictionary<Type, RelationalTypeMapping> _clrTypeMappings;

        /// <inheritdoc />
        public OpenEdgeTypeMappingSource(TypeMappingSourceDependencies dependencies, RelationalTypeMappingSourceDependencies relationalDependencies)
            : base(dependencies, relationalDependencies)
        {
            ValueConverter<TimeOnly, TimeSpan> clock = new ValueConverter<TimeOnly, TimeSpan>(
                value => value.ToTimeSpan(), value => TimeOnly.FromTimeSpan(value));
            StringTypeMapping guidText = new StringTypeMapping("varchar(36)", DbType.AnsiString, false, 36);
            GuidToStringConverter guid = new GuidToStringConverter();
            // SQL TINYINT is signed. Bind both types as Int16 because ODBC's Byte is unsigned.
            ShortTypeMapping tiny = new ShortTypeMapping("tinyint", DbType.Int16);
            ValueConverter<sbyte, short> signed = new ValueConverter<sbyte, short>(value => value, value => checked((sbyte)value));
            ValueConverter<byte, short> unsigned = new ValueConverter<byte, short>(value => value, value => checked((byte)value));
            // The next wider signed representation preserves unsigned ranges and sort order.
            ValueConverter<ushort, int> unsignedShort = new ValueConverter<ushort, int>(value => value, value => checked((ushort)value));
            ValueConverter<uint, long> unsignedInt = new ValueConverter<uint, long>(value => value, value => checked((uint)value));
            ValueConverter<ulong, decimal> unsignedLong = new ValueConverter<ulong, decimal>(value => value, value => checked((ulong)value));
            DecimalTypeMapping unsignedLongStore = new DecimalTypeMapping("decimal(20,0)", DbType.Decimal, 20, 0);
            RelationalTypeMapping tinyint = (RelationalTypeMapping)tiny.WithComposedConverter(signed);
            // Mapping for code first scenarios.
            // Used when EF Core knows the .NET type and needs to determine the database type
            _clrTypeMappings
                = new Dictionary<Type, RelationalTypeMapping>
                {
                    { typeof(int), _integer },
                    { typeof(long), _bigint },
                    { typeof(DateTime), _timeStamp },
                    { typeof(TimeOnly), (RelationalTypeMapping)this._time.WithComposedConverter(
                        clock, jsonValueReaderWriter: JsonTimeOnlyReaderWriter.Instance) },
                    { typeof(Guid), (RelationalTypeMapping)guidText.WithComposedConverter(guid) },
                    { typeof(bool), _boolean },
                    { typeof(sbyte), tinyint },
                    { typeof(byte), (RelationalTypeMapping)this._smallint.WithComposedConverter(unsigned) },
                    { typeof(ushort), (RelationalTypeMapping)this._integer.WithComposedConverter(unsignedShort) },
                    { typeof(uint), (RelationalTypeMapping)this._bigint.WithComposedConverter(unsignedInt) },
                    { typeof(ulong), (RelationalTypeMapping)unsignedLongStore.WithComposedConverter(unsignedLong) },
                    { typeof(byte[]), OpenEdgeBinaryTypeMapping.Default },
                    { typeof(double), _double },
                    { typeof(DateTimeOffset), _timestampTimezone },
                    { typeof(short), _smallint },
                    { typeof(float), _float },
                    { typeof(decimal), _decimal },
                    { typeof(TimeSpan), _time },
                    { typeof(DateOnly), _dateOnly },
                };

            // Mapping for database first scenarios or explicit column types ([Column(TypeName = "decimal(18,2)")]).
            // Used when EF Core knows the database type and needs to determine the .NET type
            _storeTypeMappings
                = new Dictionary<string, RelationalTypeMapping>(StringComparer.OrdinalIgnoreCase)
                {
                    { "bigint", _bigint },
                    { "int64", _bigint },
                    { "binary varying", _binary },
                    { "raw", _binary },
                    { "binary", _binary },
                    { "blob", _blob },
                    { "lvarbinary", _blob },
                    { "bit", _boolean },
                    { "logical", _boolean },
                    { "char varying", _char },
                    { "char", _char },
                    { "character varying", _char },
                    { "character", _char },
                    { "clob", _clob },
                    { "lvarchar", _clob },
                    { "date", _dateOnly },
                    { "datetime", _timeStamp },
                    { "datetime2", _timeStamp },
                    { "datetimeoffset", _timestampTimezone },
                    { "datetime-tz", _timestampTimezone },
                    { "timestamp with time zone", _timestampTimezone },
                    { "dec", _decimal },
                    { "decimal", _decimal },
                    { "double precision", _double },
                    { "double", _double },
                    { "float", _double },
                    { "image", _binary },
                    { "int", _integer },
                    { "integer", _integer },
                    { "money", _decimal },
                    { "numeric", _decimal },
                    { "real", _float },
                    { "recid", _char },
                    { "smalldatetime", _timeStamp },
                    { "smallint", _smallint},
                    { "short", _smallint},
                    { "smallmoney", _decimal },
                    { "text", _char},
                    { "time", _time },
                    { "timestamp", _timeStamp },
                    { "timestamp_timezone", _timestampTimezone },
                    { "timestamp-timezone", _timestampTimezone },
                    { "tinyint", tinyint },
                    { "varbinary", _binary },
                    { "varchar", _varchar }
                };
        }

        protected override RelationalTypeMapping FindMapping(in RelationalTypeMappingInfo mappingInfo)
        {
            RelationalTypeMapping mapping = base.FindMapping(mappingInfo) ?? this.FindRawMapping(mappingInfo);
            // A bare explicit type and HasMaxLength are independent facets. EF must
            // carry their combined store type into migrations and compiled models.
            bool useSize = mappingInfo.Size is > 0 and <= VARCHAR_MAX_SIZE
                && (string.Equals(mappingInfo.StoreTypeName, "varchar", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mappingInfo.StoreTypeName, "char", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mappingInfo.StoreTypeName, "varbinary", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mappingInfo.StoreTypeName, "binary", StringComparison.OrdinalIgnoreCase));
            return mapping?.Clone(mappingInfo, storeTypePostfix: useSize ? StoreTypePostfix.Size : null);
        }

        private RelationalTypeMapping FindRawMapping(RelationalTypeMappingInfo mappingInfo)
        {
            // The .NET type (e.g., typeof(string))
            var clrType = mappingInfo.ClrType;
            
            // Full database type name (e.g., "varchar(100)")
            var storeTypeName = mappingInfo.StoreTypeName;
            
            // Base type name (e.g., "varchar")
            var storeTypeNameBase = mappingInfo.StoreTypeNameBase;

            // Storage accepts the full VARCHAR range. JSON lookup functions
            // enforce their smaller argument limit during query translation.
            if (clrType == typeof(JsonTypePlaceholder)
                && (storeTypeName == null || string.Equals(storeTypeNameBase, "clob", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(storeTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase)
                    && mappingInfo.Size is > 0 and <= VARCHAR_MAX_SIZE))
            {
                return this._json;
            }

            if (clrType == typeof(byte[]) && mappingInfo.ElementTypeMapping != null)
            {
                // Explicit primitive collections use EF's JSON array mapping. Scalar byte arrays remain binary.
                return null;
            }

            if (storeTypeName == null && clrType is { IsEnum: true } && clrType.GetEnumUnderlyingType() == typeof(ulong))
            {
                return this.MapUnsignedLongEnum(clrType, mappingInfo.JsonValueReaderWriter);
            }

            if (clrType == typeof(byte) && (string.Equals(storeTypeNameBase, "smallint", StringComparison.OrdinalIgnoreCase)
                || string.Equals(storeTypeNameBase, "tinyint", StringComparison.OrdinalIgnoreCase)))
            {
                return this._clrTypeMappings[typeof(byte)];
            }

            if (clrType == typeof(TimeOnly) && string.Equals(storeTypeNameBase, "time", StringComparison.OrdinalIgnoreCase))
            {
                return this._clrTypeMappings[typeof(TimeOnly)];
            }

            if (clrType == typeof(Guid) && string.Equals(storeTypeNameBase, "varchar", StringComparison.OrdinalIgnoreCase))
            {
                return this._clrTypeMappings[typeof(Guid)];
            }

            if (clrType == typeof(decimal)
                && (storeTypeName == null || string.Equals(storeTypeName, "decimal", StringComparison.OrdinalIgnoreCase)))
            {
                int precision = mappingInfo.Precision ?? 18;
                int scale = mappingInfo.Scale ?? 2;
                return new DecimalTypeMapping($"decimal({precision},{scale})", DbType.Decimal, precision, scale);
            }

            // LOBs cannot back a primary key or index in OpenEdge.
            if (clrType == typeof(byte[]) && storeTypeName == null && (mappingInfo.Size is > 0 || mappingInfo.IsKeyOrIndex))
            {
                int length = mappingInfo.Size ?? DEFAULT_INDEX_SIZE;
                return length > VARCHAR_MAX_SIZE
                    ? new OpenEdgeBinaryTypeMapping($"blob({length})", length)
                    : new OpenEdgeBinaryTypeMapping($"varbinary({length})", length);
            }

            // Database first or explicit column type scenario
            if (storeTypeName != null)
            {
                /*
                 * Handle float logic. Example case:
                 * 
                 * Handling case with explicit column type annotation
                 *   public class Product
                 *   {
                 *       [Column(TypeName = "float(24)")] // ← Store type specified
                 *       public float Precision { get; set; } // ← CLR type known
                 *   }
                 *
                 * EF Core calls FindRawMapping with:
                 *   clrType = typeof(float)
                 *   storeTypeName = "float(24)"
                 *   storeTypeNameBase = "float"
                 *   mappingInfo.Size = 24
                 */
                if (clrType == typeof(float)
                    && mappingInfo.Size != null
                    && mappingInfo.Size <= 24
                    && (storeTypeNameBase.Equals("float", StringComparison.OrdinalIgnoreCase)
                        || storeTypeNameBase.Equals("double precision", StringComparison.OrdinalIgnoreCase)))
                {
                    return _float; // Use single precision
                }
                
                // Otherwise it would use _double (double precision)

                // Try full name first: "varchar(100)"
                if (_storeTypeMappings.TryGetValue(storeTypeName, out var mapping)
                    // Then try base name: "varchar" 
                    || _storeTypeMappings.TryGetValue(storeTypeNameBase, out mapping))
                {
                    // Some kind of incompatibility check
                    return clrType == null
                           || mapping.ClrType == clrType
                        ? mapping
                        : null;
                }
            }

            // Code first scenario
            if (clrType != null)
            {
                if (_clrTypeMappings.TryGetValue(clrType, out var mapping))
                {
                    return mapping;
                }

                // Special handling for string types with size/length specifications
                if (clrType == typeof(string))
                {
                    // EF uses -1 for an explicitly unbounded property. Request
                    // the largest CLOB so its width survives scaffolding.
                    if (mappingInfo.Size == -1)
                    {
                        return new StringTypeMapping($"clob({LOB_MAX_SIZE})", DbType.AnsiString, false);
                    }

                    var isAnsi = mappingInfo.IsUnicode == false;
                    var isFixedLength = mappingInfo.IsFixedLength == true;
                    var baseName = (isFixedLength ? "CHAR" : "VARCHAR");
                    int size = mappingInfo.Size ?? (mappingInfo.IsKeyOrIndex ? DEFAULT_INDEX_SIZE : isFixedLength ? 2000 : VARCHAR_MAX_SIZE);
                    if (size > VARCHAR_MAX_SIZE)
                    {
                        return new StringTypeMapping($"clob({size})", DbType.AnsiString, false, size);
                    }

                    var dbType = isAnsi
                        ? (isFixedLength ? DbType.AnsiStringFixedLength : DbType.AnsiString)
                        : (isFixedLength ? DbType.StringFixedLength : (DbType?)null);


                    return new StringTypeMapping(
                        $"{baseName}({size})",
                        dbType,
                        !isAnsi,
                        size);
                }
            }

            return null;
        }

        private RelationalTypeMapping MapUnsignedLongEnum(Type enumType, JsonValueReaderWriter readerWriter)
        {
            IValueConverterSelector converters = base.Dependencies.ValueConverterSelector;
            ValueConverter storageConverter = converters.Select(enumType, typeof(ulong)).First().Create();
            if (readerWriter == null)
            {
                // EF's relational JSON format interprets the enum's 64 bits as signed. Keep that
                // reversible conversion separate from DECIMAL(20,0) so SQL ordering stays unsigned.
                ValueConverter jsonConverter = converters.Select(enumType, typeof(long)).First().Create();
                CoreTypeMapping jsonMapping = this._bigint.WithComposedConverter(jsonConverter);
                readerWriter = jsonMapping.JsonValueReaderWriter;
            }

            RelationalTypeMapping storage = this._clrTypeMappings[typeof(ulong)];
            return (RelationalTypeMapping)storage.WithComposedConverter(storageConverter, jsonValueReaderWriter: readerWriter);
        }
    }
}
