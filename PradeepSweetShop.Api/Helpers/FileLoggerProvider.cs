using Microsoft.Extensions.Logging;

namespace PradeepSweetShop.Api.Helpers;

public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly LogLevel _minLevel;
    private readonly int _retentionDays;
    private readonly Lock _writeLock = new();
    private DateOnly _lastCleanupDate;

    public FileLoggerProvider(string directory, LogLevel minLevel = LogLevel.Information, int retentionDays = 30)
    {
        _directory = directory;
        _minLevel = minLevel;
        _retentionDays = Math.Max(1, retentionDays);
        Directory.CreateDirectory(_directory);
        CleanupOldLogs(DateOnly.FromDateTime(DateTime.UtcNow));
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    internal bool IsEnabled(string categoryName, LogLevel logLevel)
    {
        if (logLevel == LogLevel.None || logLevel < _minLevel) return false;
        // Keep logs readable by logging Warning+ for framework categories and minLevel+ for app code.
        if (categoryName.StartsWith("PradeepSweetShop", StringComparison.Ordinal)) return true;
        return logLevel >= LogLevel.Warning;
    }

    internal void WriteEntry(string categoryName, LogLevel logLevel, EventId eventId, string message, Exception? exception)
    {
        var now = DateTimeOffset.Now;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var line = $"{now:yyyy-MM-dd HH:mm:ss.fff zzz} [{logLevel,-11}] {categoryName} ({eventId.Id}): {message}";
        if (exception is not null)
        {
            line += $"{Environment.NewLine}{exception}";
        }

        lock (_writeLock)
        {
            try
            {
                if (today != _lastCleanupDate)
                {
                    CleanupOldLogs(today);
                }
                var path = Path.Combine(_directory, $"api-{today:yyyy-MM-dd}.log");
                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private void CleanupOldLogs(DateOnly today)
    {
        _lastCleanupDate = today;
        var cutoff = today.AddDays(-_retentionDays).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        try
        {
            foreach (var file in Directory.EnumerateFiles(_directory, "api-*.log"))
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => provider.IsEnabled(categoryName, logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var message = formatter(state, exception);
            provider.WriteEntry(categoryName, logLevel, eventId, message, exception);
        }
    }
}
