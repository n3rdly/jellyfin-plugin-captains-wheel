using Microsoft.Extensions.Logging;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests;

/// <summary>
/// Writes the log to the output of the current test. The plugin logs most errors instead of
/// throwing them, so without this a failing test would not show the reason.
/// </summary>
internal sealed class TestOutputLoggerProvider : ILoggerProvider, ILogger
{
    private readonly ITestOutputHelper? _output = TestContext.Current.TestOutputHelper;

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            _output?.WriteLine($"{logLevel}: {formatter(state, exception)} {exception}");
        }
    }

    public void Dispose()
    {
        // Nothing to dispose, but required by ILoggerProvider.
    }
}
