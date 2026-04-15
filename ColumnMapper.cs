using System;
using System.Data;
using ParquetSharp;

namespace FsiDataModernizationEtl;

public enum ParquetDataType
{
    String,
    Int32,
    Int64,
    Float,
    Double,
    Decimal,
    Boolean,
    Date,
    Timestamp,
    ByteArray
}

public class ColumnInfo
{
    public string Name { get; set; } = string.Empty;
    public Type ClrType { get; set; } = typeof(string);
    public ParquetDataType ParquetType { get; set; } = ParquetDataType.String;
    public bool IsNullable { get; set; } = true;
    public int Precision { get; set; } = 38;
    public int Scale { get; set; } = 10;

    public Column ToParquetColumn()
    {
        return ParquetType switch
        {
            ParquetDataType.String => new Column<string?>(Name),
            ParquetDataType.Int32 => new Column<int?>(Name),
            ParquetDataType.Int64 => new Column<long?>(Name),
            ParquetDataType.Float => new Column<float?>(Name),
            ParquetDataType.Double => new Column<double?>(Name),
            // Use double for decimal since Decimal128 has accessibility issues
            ParquetDataType.Decimal => new Column<double?>(Name),
            ParquetDataType.Boolean => new Column<bool?>(Name),
            ParquetDataType.Date => new Column<DateTime?>(Name, LogicalType.Timestamp(true, TimeUnit.Micros)),
            ParquetDataType.Timestamp => new Column<DateTime?>(Name, LogicalType.Timestamp(true, TimeUnit.Micros)),
            ParquetDataType.ByteArray => new Column<byte[]?>(Name),
            _ => new Column<string?>(Name)
        };
    }
}

public static class ColumnMapper
{
    public static ColumnInfo[] MapColumns(DataTable schemaTable)
    {
        var columns = new List<ColumnInfo>();

        foreach (DataRow row in schemaTable.Rows)
        {
            var columnName = row["ColumnName"]?.ToString() ?? $"Column{columns.Count}";
            var dataType = row["DataType"] as Type ?? typeof(string);
            var isNullable = row["AllowDBNull"] as bool? ?? true;
            
            // Get precision and scale for decimal types
            int precision = 38;
            int scale = 10;
            if (row.Table.Columns.Contains("NumericPrecision"))
            {
                var precObj = row["NumericPrecision"];
                if (precObj != null && precObj != DBNull.Value)
                {
                    precision = Convert.ToInt32(precObj);
                    if (precision <= 0 || precision > 38) precision = 38;
                }
            }
            if (row.Table.Columns.Contains("NumericScale"))
            {
                var scaleObj = row["NumericScale"];
                if (scaleObj != null && scaleObj != DBNull.Value)
                {
                    scale = Convert.ToInt32(scaleObj);
                    if (scale < 0) scale = 0;
                    if (scale > precision) scale = precision;
                }
            }

            var columnInfo = new ColumnInfo
            {
                Name = columnName,
                ClrType = dataType,
                IsNullable = isNullable,
                ParquetType = MapToParquetType(dataType),
                Precision = precision,
                Scale = scale
            };

            columns.Add(columnInfo);
        }

        return columns.ToArray();
    }

    private static ParquetDataType MapToParquetType(Type clrType)
    {
        // Handle nullable types
        var underlyingType = Nullable.GetUnderlyingType(clrType) ?? clrType;

        return underlyingType switch
        {
            Type t when t == typeof(string) => ParquetDataType.String,
            Type t when t == typeof(char) => ParquetDataType.String,
            
            Type t when t == typeof(byte) => ParquetDataType.Int32,
            Type t when t == typeof(sbyte) => ParquetDataType.Int32,
            Type t when t == typeof(short) => ParquetDataType.Int32,
            Type t when t == typeof(ushort) => ParquetDataType.Int32,
            Type t when t == typeof(int) => ParquetDataType.Int32,
            Type t when t == typeof(uint) => ParquetDataType.Int64,
            
            Type t when t == typeof(long) => ParquetDataType.Int64,
            Type t when t == typeof(ulong) => ParquetDataType.Int64,
            
            Type t when t == typeof(float) => ParquetDataType.Float,
            Type t when t == typeof(double) => ParquetDataType.Double,
            
            // Decimal will be stored as double to avoid Decimal128 issues
            Type t when t == typeof(decimal) => ParquetDataType.Decimal,
            
            Type t when t == typeof(bool) => ParquetDataType.Boolean,
            
            Type t when t == typeof(DateTime) => ParquetDataType.Timestamp,
            Type t when t == typeof(DateTimeOffset) => ParquetDataType.Timestamp,
            Type t when t == typeof(DateOnly) => ParquetDataType.Date,
            Type t when t == typeof(TimeOnly) => ParquetDataType.Int64, // Stored as ticks
            Type t when t == typeof(TimeSpan) => ParquetDataType.Int64, // Stored as ticks
            
            Type t when t == typeof(byte[]) => ParquetDataType.ByteArray,
            Type t when t == typeof(Guid) => ParquetDataType.String, // Store GUID as string
            
            _ => ParquetDataType.String // Default fallback
        };
    }
}
