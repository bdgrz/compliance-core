using Microsoft.Extensions.Logging;

namespace Bdgrz.Compliance.Tests.E2E;

sealed record LogRecord(string Category, LogLevel Level, string? EventName, string Message,
    IReadOnlyList<KeyValuePair<string, object?>> State, string? ExceptionText, long RecordedTimestamp)
{
    public object? Value(string key) => State.FirstOrDefault(pair => pair.Key == key).Value;
}
