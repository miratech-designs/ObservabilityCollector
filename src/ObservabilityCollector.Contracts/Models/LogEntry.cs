using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// A structured log entry from a monitored application.
/// </summary>
public record LogEntry
{
    /// <summary>The application identity.</summary>
    public required AppIdentity App { get; init; }

    /// <summary>Process ID that generated this log entry.</summary>
    public required string ProcessId { get; init; }

    /// <summary>The log level.</summary>
    public LogLevel Level { get; init; }

    /// <summary>The log message.</summary>
    public required string Message { get; init; }

    /// <summary>UTC timestamp when this log was created.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Optional structured properties for the log entry.
    /// </summary>
    public IReadOnlyDictionary<string, object>? Properties { get; init; }

    /// <summary>Exception info if this was an error log.</summary>
    public ExceptionInfo? Exception { get; init; }

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public LogEntry WithTimestamp(DateTimeOffset timestamp) => this with { Timestamp = timestamp };

    public static LogEntry Info(AppIdentity app, string processId, string message, object? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            Level = LogLevel.Information,
            Message = message,
            Properties = properties is not null ? ToDictionary(properties) : null
        };

    public static LogEntry Warning(AppIdentity app, string processId, string message, object? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            Level = LogLevel.Warning,
            Message = message,
            Properties = properties is not null ? ToDictionary(properties) : null
        };

    public static LogEntry Error(AppIdentity app, string processId, string message, Exception? exception = null, object? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            Level = LogLevel.Error,
            Message = message,
            Properties = properties is not null ? ToDictionary(properties) : null,
            Exception = exception is not null ? ExceptionInfo.FromException(exception) : null
        };

    public static LogEntry Debug(AppIdentity app, string processId, string message, object? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            Level = LogLevel.Debug,
            Message = message,
            Properties = properties is not null ? ToDictionary(properties) : null
        };

    public static LogEntry Critical(AppIdentity app, string processId, string message, Exception? exception = null, object? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            Level = LogLevel.Critical,
            Message = message,
            Properties = properties is not null ? ToDictionary(properties) : null,
            Exception = exception is not null ? ExceptionInfo.FromException(exception) : null
        };

    private static IReadOnlyDictionary<string, object> ToDictionary(object properties)
    {
        var dict = new Dictionary<string, object>();
        foreach (var prop in properties.GetType().GetProperties())
        {
            dict[prop.Name] = prop.GetValue(properties) ?? "null";
        }
        return dict;
    }
}