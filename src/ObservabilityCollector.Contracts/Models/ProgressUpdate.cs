using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Progress update from a running process.
/// </summary>
public record ProgressUpdate
{
    /// <summary>The application identity.</summary>
    public required AppIdentity App { get; init; }

    /// <summary>
    /// Unique identifier for the process (e.g., "import-customers", "daily-report").
    /// Must be consistent across updates for the same logical process.
    /// </summary>
    public required string ProcessId { get; init; }

    /// <summary>Human-readable name for the process.</summary>
    public required string ProcessName { get; init; }

    /// <summary>
    /// Completion percentage (0-100). Use 0 when starting, 100 when completed.
    /// </summary>
    public double PercentComplete { get; init; }

    /// <summary>Current step description (e.g., "Processing batch 42/100").</summary>
    public required string CurrentStep { get; init; }

    /// <summary>The current status of the process.</summary>
    public ProgressStatus Status { get; init; } = ProgressStatus.Running;

    /// <summary>UTC timestamp when this update was created.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Optional additional properties for process-specific data.
    /// Keys should avoid spaces and special characters for compatibility.
    /// </summary>
    public IReadOnlyDictionary<string, object>? Properties { get; init; }

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public ProgressUpdate WithTimestamp(DateTimeOffset timestamp) => this with { Timestamp = timestamp };

    public static ProgressUpdate Running(AppIdentity app, string processId, string processName, double percent, string step, IReadOnlyDictionary<string, object>? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            ProcessName = processName,
            PercentComplete = percent,
            CurrentStep = step,
            Status = ProgressStatus.Running,
            Properties = properties
        };

    public static ProgressUpdate Completed(AppIdentity app, string processId, string processName, double percent, string finalStep, IReadOnlyDictionary<string, object>? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            ProcessName = processName,
            PercentComplete = percent,
            CurrentStep = finalStep,
            Status = ProgressStatus.Completed,
            Properties = properties
        };

    public static ProgressUpdate Failed(AppIdentity app, string processId, string processName, double percent, string step, IReadOnlyDictionary<string, object>? properties = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            ProcessName = processName,
            PercentComplete = percent,
            CurrentStep = step,
            Status = ProgressStatus.Failed,
            Properties = properties
        };
}