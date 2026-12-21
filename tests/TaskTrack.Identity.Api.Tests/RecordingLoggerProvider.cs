using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TaskTrack.Identity.Api.Tests;

/// <summary>Keeps the level of every log entry, so tests can check what was logged as an error.</summary>
public sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<LogLevel> _levels = new();

    public IReadOnlyCollection<LogLevel> Levels => _levels;

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) => _levels.Enqueue(logLevel);

    public void Dispose()
    {
    }
}
