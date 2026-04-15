using System;
using System.IO;

namespace FsiDataModernizationEtl;

public class Program
{
    public static int Main(string[] args)
    {
        using var logger = new Logger();
        
        if (args.Length < 3)
        {
            ShowUsage();
            logger.LogError("Insufficient arguments");
            return -1;
        }

        try
        {
            var config = ParseArguments(args);
            
            if (!File.Exists(config.SqlQueryFilePath))
            {
                logger.LogError($"SQL query file not found: {config.SqlQueryFilePath}");
                return -2;
            }

            var sqlQuery = File.ReadAllText(config.SqlQueryFilePath);
            
            logger.Log($"ODBC DSN: {config.OdbcDsn}");
            logger.Log($"SQL Query File: {config.SqlQueryFilePath}");
            logger.Log($"Output Parquet: {config.OutputParquetPath}");
            logger.Log($"Rows Per Batch: {config.RowsPerBatch}");
            logger.Log($"Compression Level: {config.CompressionLevel}");
            logger.Log($"Progress Report Period: {config.ProgressReportPeriod}");
            logger.Log("");
            logger.Log("Starting export...");

            var exporter = new ParquetExporter(config);
            exporter.ProgressChanged += (sender, e) =>
            {
                logger.Log($"Progress: {e.RowsProcessed:N0} rows processed...");
            };

            var result = exporter.Export(sqlQuery);
            
            logger.Log("");
            logger.LogSummary(result.TotalRows);
            logger.Log($"Output file: {config.OutputParquetPath}");
            logger.Log($"File size: {new FileInfo(config.OutputParquetPath).Length:N0} bytes");
            logger.Log($"Log file: {logger.LogFilePath}");
            
            return 0;
        }
        catch (ArgumentException ex)
        {
            logger.LogError(ex.Message);
            return -6;
        }
        catch (OdbcConnectionException ex)
        {
            logger.LogError($"ODBC Connection: {ex.Message}");
            return -3;
        }
        catch (SqlExecutionException ex)
        {
            logger.LogError($"SQL Execution: {ex.Message}");
            return -4;
        }
        catch (ParquetWriteException ex)
        {
            logger.LogError($"Parquet Write: {ex.Message}");
            return -5;
        }
        catch (Exception ex)
        {
            logger.LogError($"Unexpected: {ex.Message}");
            logger.LogError(ex.StackTrace ?? "");
            return -99;
        }
    }

    private static ExportConfig ParseArguments(string[] args)
    {
        var config = new ExportConfig
        {
            OdbcDsn = args[0],
            SqlQueryFilePath = args[1],
            OutputParquetPath = args[2]
        };

        for (int i = 3; i < args.Length; i++)
        {
            var parts = args[i].Split('=', 2);
            if (parts.Length != 2)
            {
                throw new ArgumentException($"Invalid argument format: {args[i]}. Expected format: Name=Value");
            }

            var name = parts[0].Trim();
            var value = parts[1].Trim();

            switch (name.ToLowerInvariant())
            {
                case "rowsperbatch":
                    if (!int.TryParse(value, out var rowsPerBatch) || rowsPerBatch <= 0)
                        throw new ArgumentException($"Invalid RowsPerBatch value: {value}");
                    config.RowsPerBatch = rowsPerBatch;
                    break;

                case "compressionlevel":
                    if (!int.TryParse(value, out var compressionLevel) || compressionLevel < 1 || compressionLevel > 22)
                        throw new ArgumentException($"Invalid CompressionLevel value: {value}. Must be 1-22.");
                    config.CompressionLevel = compressionLevel;
                    break;

                case "progressreportperiod":
                    if (!int.TryParse(value, out var progressPeriod) || progressPeriod <= 0)
                        throw new ArgumentException($"Invalid ProgressReportPeriod value: {value}");
                    config.ProgressReportPeriod = progressPeriod;
                    break;

                default:
                    throw new ArgumentException($"Unknown argument: {name}");
            }
        }

        return config;
    }

    private static void ShowUsage()
    {
        Console.WriteLine("FSI Data Modernization ETL - Extract Legacy DB to Parquet");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  FsiDataModernizationEtl.exe <OdbcDsn> <SqlQueryFilePath> <OutputParquetPath> [Options]");
        Console.WriteLine();
        Console.WriteLine("Required Arguments:");
        Console.WriteLine("  OdbcDsn            ODBC Data Source Name for DB2 connection");
        Console.WriteLine("  SqlQueryFilePath   Path to file containing SQL query");
        Console.WriteLine("  OutputParquetPath  Path for output Parquet file");
        Console.WriteLine();
        Console.WriteLine("Optional Arguments:");
        Console.WriteLine("  RowsPerBatch=N          Rows per batch (default: 10000)");
        Console.WriteLine("  CompressionLevel=N      Zstd compression level 1-22 (default: 3)");
        Console.WriteLine("  ProgressReportPeriod=N  Report progress every N rows (default: 10000)");
        Console.WriteLine();
        Console.WriteLine("Return Codes:");
        Console.WriteLine("   0  Success");
        Console.WriteLine("  -1  Invalid parameters");
        Console.WriteLine("  -2  SQL query file not found");
        Console.WriteLine("  -3  ODBC connection failed");
        Console.WriteLine("  -4  SQL execution failed");
        Console.WriteLine("  -5  Parquet write failed");
        Console.WriteLine("  -6  Argument parsing failed");
        Console.WriteLine();
        Console.WriteLine("Log file: log_<timestamp>.txt will be created in the executable directory");
    }
}

public class ExportConfig
{
    public string OdbcDsn { get; set; } = string.Empty;
    public string SqlQueryFilePath { get; set; } = string.Empty;
    public string OutputParquetPath { get; set; } = string.Empty;
    public int RowsPerBatch { get; set; } = 10000;
    public int CompressionLevel { get; set; } = 3;
    public int ProgressReportPeriod { get; set; } = 10000;
}

public class ExportResult
{
    public long TotalRows { get; set; }
}

public class ProgressEventArgs : EventArgs
{
    public long RowsProcessed { get; set; }
}

// Custom exceptions
public class OdbcConnectionException : Exception
{
    public OdbcConnectionException(string message) : base(message) { }
    public OdbcConnectionException(string message, Exception inner) : base(message, inner) { }
}

public class SqlExecutionException : Exception
{
    public SqlExecutionException(string message) : base(message) { }
    public SqlExecutionException(string message, Exception inner) : base(message, inner) { }
}

public class ParquetWriteException : Exception
{
    public ParquetWriteException(string message) : base(message) { }
    public ParquetWriteException(string message, Exception inner) : base(message, inner) { }
}
