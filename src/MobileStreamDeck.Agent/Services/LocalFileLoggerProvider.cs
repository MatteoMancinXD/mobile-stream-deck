using System.Text;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Lightweight, dependency-free daily file logger so the background WinExe agent
/// persists diagnostics to <c>%LOCALAPPDATA%\MobileStreamDeck\logs\</c> without a console window.
/// </summary>
public sealed class LocalFileLoggerProvider : ILoggerProvider
{
    private readonly string _logDirectory;
    private readonly LogLevel _minLevel;
    private readonly object _sync = new();

    public LocalFileLoggerProvider(string logDirectory, LogLevel minLevel = LogLevel.Information)
    {
        _logDirectory = logDirectory;
        _minLevel = minLevel;
    }

    public ILogger CreateLogger(string categoryName) => new LocalFileLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void WriteEntry(LogLevel logLevel, string categoryName, EventId eventId, string message, Exception? exception)
    {
        if (logLevel < _minLevel)
        {
            return;
        }

        var now = DateTimeOffset.Now;
        var sb = new StringBuilder();
        sb.Append('[').Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("] ");
        sb.Append('[').Append(logLevel).Append("] ");
        sb.Append(categoryName).Append(": ").Append(message);

        if (exception is not null)
        {
            sb.AppendLine().Append(exception);
        }

        sb.AppendLine();

        try
        {
            lock (_sync)
            {
                Directory.CreateDirectory(_logDirectory);
                var filePath = Path.Combine(_logDirectory, $"agent-{now:yyyyMMdd}.log");
                File.AppendAllText(filePath, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Never crash the agent if logging to disk fails.
        }
    }

    private sealed class LocalFileLogger(LocalFileLoggerProvider provider, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= provider._minLevel;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var message = formatter(state, exception);
            if (string.IsNullOrEmpty(message) && exception is null)
            {
                return;
            }

            provider.WriteEntry(logLevel, categoryName, eventId, message, exception);
        }
    }
}
