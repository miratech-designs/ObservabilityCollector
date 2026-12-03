using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Summary of a process for display in the dashboard.
/// </summary>
public record ProcessSummary
{
    /// <summary>Unique process identifier.</summary>
    public required string ProcessId { get; init; }

    /// <summary>Human-readable process name.</summary>
    public required string ProcessName { get; init; }

    /// <summary>Current status of the process.</summary>
    public ProgressStatus Status { get; init; }

    /// <summary>Completion percentage (0-100).</summary>
    public double PercentComplete { get; init; }

    /// <summary>Current step description.</summary>
    public required string CurrentStep { get; init; }

    /// <summary>UTC timestamp when the process started.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>UTC timestamp when the process completed (null if still running).</summary>
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>Total number of log entries for this process.</summary>
    public long LogCount { get; init; }

    /// <summary>Number of error-level log entries.</summary>
    public long ErrorCount { get; init; }

    /// <summary>Last time this process was updated.</summary>
    public DateTimeOffset LastUpdated { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Duration in seconds (null if still running).</summary>
    public double? DurationSeconds => CompletedAt is { } completed
        ? (completed - StartedAt).TotalSeconds
        : (DateTimeOffset.UtcNow - StartedAt).TotalSeconds;

    /// <summary>
    /// Creates a process summary from process state.
    /// </summary>
    public static ProcessSummary Create(
        string processId,
        string processName,
        ProgressStatus status,
        double percentComplete,
        string currentStep,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        long logCount,
        long errorCount,
        DateTimeOffset lastUpdated) =>
        new()
        {
            ProcessId = processId,
            ProcessName = processName,
            Status = status,
            PercentComplete = percentComplete,
            CurrentStep = currentStep,
            StartedAt = startedAt,
            CompletedAt = completedAt,
            LogCount = logCount,
            ErrorCount = errorCount,
            LastUpdated = lastUpdated
        };
}