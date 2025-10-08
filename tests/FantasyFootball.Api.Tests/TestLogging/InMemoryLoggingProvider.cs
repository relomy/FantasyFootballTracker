using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Api.Tests.TestLogging;

/// <summary>
/// Captures logs in-memory for test assertions.
/// </summary>
public sealed class InMemoryLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentBag<LogEntry> _entries = new();

    public IReadOnlyCollection<LogEntry> Entries => _entries;

    public ILogger CreateLogger(string categoryName) => new InMemoryLogger(categoryName, _entries);

    public void Dispose() { }

    public sealed record LogEntry(
        string Category,
        LogLevel Level,
        string Message,
        Exception? Exception
    );

    private sealed class InMemoryLogger(string category, ConcurrentBag<LogEntry> entries) : ILogger
    {
        IDisposable ILogger.BeginScope<TState>(TState state) => default!;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            entries.Add(new LogEntry(category, logLevel, formatter(state, exception), exception));
        }
    }
}
