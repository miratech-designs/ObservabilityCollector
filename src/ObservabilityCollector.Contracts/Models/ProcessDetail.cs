using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Detailed information about a specific process.
/// </summary>
public record ProcessDetail
{
    /// <summary>The application identity.</summary>
    public required AppIdentity App { get; init; }

    /// <summary>Process ID.</summary>
    public required string ProcessId { get; init; }

    /// <summary>Human-readable process name.</summary>
    public required string ProcessName { get; init; }

    /// <summary>Current status.</summary>
    public ProgressStatus Status { get; init; }

    /// <summary>Completion percentage.</summary>
    public double PercentComplete { get; init; }

    /// <summary>Current step description.</summary>
    public required string CurrentStep { get; init; }

    /// <summary>Start time.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>End time (null if still running).</summary>
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>Duration in seconds.</summary>
    public double? DurationSeconds => CompletedAt is { } completed
        ? (completed - StartedAt).TotalSeconds
        : (DateTimeOffset.UtcNow - StartedAt).TotalSeconds;

    /// <summary>Recent log entries.</summary>
    public required LogEntry[] RecentLogs { get; init; }

    /// <summary>Metric samples for key metrics.</summary>
    public required MetricSample[] Metrics { get; init; }

    /// <summary>Metadata/properties from last progress update.</summary>
    public IReadOnlyDictionary<string, object>? Properties { get; init; }

    /// <summary>Last time this process was updated.</summary>
    public DateTimeOffset LastUpdated { get; init; } = DateTimeOffset.UtcNow;

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public ProcessDetail WithLogs(LogEntry[] logs) => this with { RecentLogs = logs };
}