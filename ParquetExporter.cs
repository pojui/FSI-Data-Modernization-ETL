using System;
using System.Data;
using System.Data.Odbc;
using System.IO;
using ParquetSharp;

namespace FsiDataModernizationEtl;

public class ParquetExporter
{
    private readonly ExportConfig _config;
    
    public event EventHandler<ProgressEventArgs>? ProgressChanged;

    public ParquetExporter(ExportConfig config)
    {
        _config = config;
    }

    public ExportResult Export(string sqlQuery)
    {
        var result = new ExportResult();

        try
        {
            using var connection = new OdbcConnection($"DSN={_config.OdbcDsn}");
            connection.Open();

            using var command = new OdbcCommand(sqlQuery, connection);
            command.CommandTimeout = 0; // No timeout for large queries

            using var reader = command.ExecuteReader();
            
            var schema = reader.GetSchemaTable();
            if (schema == null)
            {
                throw new SqlExecutionException("Failed to retrieve schema from query result.");
            }

            var columns = ColumnMapper.MapColumns(schema);
            var parquetColumns = columns.Select(c => c.ToParquetColumn()).ToArray();

            // Create WriterProperties with Zstd compression
            using var propertiesBuilder = new WriterPropertiesBuilder();
            propertiesBuilder.Compression(Compression.Zstd);
            propertiesBuilder.CompressionLevel(_config.CompressionLevel);
            using var writerProperties = propertiesBuilder.Build();

            // Create Parquet file
            using var fileWriter = new ParquetFileWriter(
                _config.OutputParquetPath,
                parquetColumns,
                writerProperties);

            long totalRows = 0;
            var batch = new List<object?[]>(_config.RowsPerBatch);

            while (reader.Read())
            {
                var row = new object?[columns.Length];
                for (int i = 0; i < columns.Length; i++)
                {
                    row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }
                batch.Add(row);

                if (batch.Count >= _config.RowsPerBatch)
                {
                    WriteBatch(fileWriter, columns, batch);
                    totalRows += batch.Count;
                    batch.Clear();

                    if (totalRows % _config.ProgressReportPeriod == 0)
                    {
                        OnProgressChanged(totalRows);
                    }
                }
            }

            // Write remaining rows
            if (batch.Count > 0)
            {
                WriteBatch(fileWriter, columns, batch);
                totalRows += batch.Count;
            }

            result.TotalRows = totalRows;
            OnProgressChanged(totalRows);
        }
        catch (OdbcException ex)
        {
            if (ex.Message.Contains("connection") || ex.Message.Contains("DSN"))
            {
                throw new OdbcConnectionException($"Failed to connect to ODBC DSN '{_config.OdbcDsn}': {ex.Message}", ex);
            }
            throw new SqlExecutionException($"SQL execution failed: {ex.Message}", ex);
        }
        catch (IOException ex)
        {
            throw new ParquetWriteException($"Failed to write Parquet file: {ex.Message}", ex);
        }
        catch (ParquetException ex)
        {
            throw new ParquetWriteException($"Parquet error: {ex.Message}", ex);
        }

        return result;
    }

    private void WriteBatch(ParquetFileWriter fileWriter, ColumnInfo[] columns, List<object?[]> batch)
    {
        using var rowGroupWriter = fileWriter.AppendRowGroup();

        for (int colIndex = 0; colIndex < columns.Length; colIndex++)
        {
            var column = columns[colIndex];
            WriteColumn(rowGroupWriter, column, batch, colIndex);
        }
    }

    private void WriteColumn(RowGroupWriter rowGroupWriter, ColumnInfo column, List<object?[]> batch, int colIndex)
    {
        using var columnWriter = rowGroupWriter.NextColumn();

        switch (column.ParquetType)
        {
            case ParquetDataType.String:
                WriteStringColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Int32:
                WriteInt32Column(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Int64:
                WriteInt64Column(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Float:
                WriteFloatColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Double:
                WriteDoubleColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Decimal:
                WriteDecimalAsDoubleColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Boolean:
                WriteBoolColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.Date:
            case ParquetDataType.Timestamp:
                WriteTimestampColumn(columnWriter, batch, colIndex);
                break;
            case ParquetDataType.ByteArray:
                WriteByteArrayColumn(columnWriter, batch, colIndex);
                break;
            default:
                // Fallback to string
                WriteStringColumn(columnWriter, batch, colIndex);
                break;
        }
    }

    private void WriteStringColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<string?>();
        var values = batch.Select(row => row[colIndex]?.ToString()).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteInt32Column(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<int?>();
        var values = batch.Select(row => row[colIndex] == null ? (int?)null : Convert.ToInt32(row[colIndex])).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteInt64Column(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<long?>();
        var values = batch.Select(row => row[colIndex] == null ? (long?)null : Convert.ToInt64(row[colIndex])).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteFloatColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<float?>();
        var values = batch.Select(row => row[colIndex] == null ? (float?)null : Convert.ToSingle(row[colIndex])).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteDoubleColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<double?>();
        var values = batch.Select(row => row[colIndex] == null ? (double?)null : Convert.ToDouble(row[colIndex])).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteDecimalAsDoubleColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        // Store decimal as double to avoid Decimal128 accessibility issues
        var writer = columnWriter.LogicalWriter<double?>();
        var values = batch.Select(row =>
        {
            if (row[colIndex] == null) return (double?)null;
            return Convert.ToDouble(row[colIndex]);
        }).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteBoolColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<bool?>();
        var values = batch.Select(row => row[colIndex] == null ? (bool?)null : Convert.ToBoolean(row[colIndex])).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteTimestampColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<DateTime?>();
        var values = batch.Select(row =>
        {
            if (row[colIndex] == null) return (DateTime?)null;
            return Convert.ToDateTime(row[colIndex]);
        }).ToArray();
        writer.WriteBatch(values);
    }

    private void WriteByteArrayColumn(ColumnWriter columnWriter, List<object?[]> batch, int colIndex)
    {
        var writer = columnWriter.LogicalWriter<byte[]?>();
        var values = batch.Select(row => row[colIndex] as byte[]).ToArray();
        writer.WriteBatch(values);
    }

    protected virtual void OnProgressChanged(long rowsProcessed)
    {
        ProgressChanged?.Invoke(this, new ProgressEventArgs { RowsProcessed = rowsProcessed });
    }
}
