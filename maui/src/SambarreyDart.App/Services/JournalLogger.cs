using Microsoft.Extensions.Logging;

namespace SambarreyDart.App.Services;

/// <summary>
/// Recopie dans le journal les erreurs que Blazor et MAUI rattrapent eux-mêmes : sans cela, un écran qui échoue ne
/// laisse aucune trace.
/// </summary>
internal sealed class JournalLogger : ILoggerProvider, ILogger
{
    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel is LogLevel.Error or LogLevel.Critical;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel)) Diagnostics.Write($"ERREUR : {formatter(state, exception)} {exception}");
    }

    public void Dispose()
    {
    }
}
