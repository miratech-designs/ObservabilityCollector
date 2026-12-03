using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Serialized exception information for log entries.
/// </summary>
public record ExceptionInfo
{
    /// <summary>The exception type name.</summary>
    public required string Type { get; init; }

    /// <summary>The exception message.</summary>
    public required string Message { get; init; }

    /// <summary>The stack trace (may be null).</summary>
    public string? StackTrace { get; init; }

    /// <summary>The inner exception (if any).</summary>
    public ExceptionInfo? InnerException { get; init; }

    /// <summary>
    /// Creates <see cref="ExceptionInfo"/> from an exception.
    /// </summary>
    public static ExceptionInfo FromException(Exception exception)
    {
        return new ExceptionInfo
        {
            Type = exception.GetType().FullName ?? exception.GetType().Name,
            Message = exception.Message,
            StackTrace = exception.StackTrace,
            InnerException = exception.InnerException != null ? FromException(exception.InnerException) : null
        };
    }

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public override string ToString() => $"{Type}: {Message}";
}