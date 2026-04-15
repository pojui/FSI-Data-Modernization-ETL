using System;
using System.Diagnostics;
using System.IO;

namespace FsiDataModernizationEtl;

public class Logger : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly Stopwatch _stopwatch;
    private readonly string _logFilePath;

    public string LogFilePath => _logFilePath;

    public Logger()
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var exeDirectory = AppContext.BaseDirectory;
        _logFilePath = Path.Combine(exeDirectory, $"log_{timestamp}.txt");
        
        _writer = new StreamWriter(_logFilePath, append: false, encoding: System.Text.Encoding.UTF8);
        _writer.AutoFlush = true;
        _stopwatch = Stopwatch.StartNew();
        
        Log("========================================");
        Log($"FsiDataModernizationEtl Started at {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Log("========================================");
    }

    public void Log(string message)
    {
        var elapsed = _stopwatch.Elapsed;
        var line = $"[{elapsed:hh\\:mm\\:ss\\.fff}] {message}";
        _writer.WriteLine(line);
        Console.WriteLine(line);
    }

    public void LogError(string message)
    {
        var elapsed = _stopwatch.Elapsed;
        var line = $"[{elapsed:hh\\:mm\\:ss\\.fff}] ERROR: {message}";
        _writer.WriteLine(line);
        Console.Error.WriteLine(line);
    }

    public TimeSpan GetElapsed() => _stopwatch.Elapsed;

    public void LogSummary(long totalRows)
    {
        _stopwatch.Stop();
        Log("========================================");
        Log($"Export completed at {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Log($"Total rows: {totalRows:N0}");
        Log($"Total elapsed time: {_stopwatch.Elapsed:hh\\:mm\\:ss\\.fff}");
        if (totalRows > 0)
        {
            var rowsPerSecond = totalRows / _stopwatch.Elapsed.TotalSeconds;
            Log($"Average speed: {rowsPerSecond:N0} rows/second");
        }
        Log("========================================");
    }

    public void Dispose()
    {
        _writer?.Dispose();
    }
}
