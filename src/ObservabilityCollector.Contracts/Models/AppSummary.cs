using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Summary of an application for display in the dashboard.
/// </summary>
public record AppSummary
{
    /// <summary>The application identity.</summary>
    public required AppIdentity Identity { get; init; }

    /// <summary>UTC timestamp when this app was first seen.</summary>
    public DateTimeOffset FirstSeen { get; init; }

    /// <summary>UTC timestamp of the last heartbeat from this app.</summary>
    public DateTimeOffset LastHeartbeat { get; init; }

    /// <summary>All active processes for this application.</summary>
    public required ProcessSummary[] Processes { get; init; }

    /// <summary>UTC timestamp when the app was last updated.</summary>
    public DateTimeOffset LastUpdated { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Number of running processes.</summary>
    public int RunningProcesses => Processes.Count(p => p.Status == ProgressStatus.Running);

    /// <summary>Number of completed processes.</summary>
    public int CompletedProcesses => Processes.Count(p => p.Status == ProgressStatus.Completed);

    /// <summary>Number of failed processes.</summary>
    public int FailedProcesses => Processes.Count(p => p.Status == ProgressStatus.Failed);

    /// <summary>Is the application currently active (has running processes)?</summary>
    public bool IsActive => RunningProcesses > 0;

    /// <summary>Current overall progress (average of running processes).</summary>
    public double AverageProgress => Processes.Where(p => p.Status == ProgressStatus.Running).Any()
        ? Processes.Where(p => p.Status == ProgressStatus.Running).Average(p => p.PercentComplete)
        : 0;

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public AppSummary WithUpdated(DateTimeOffset timestamp) => this with { LastUpdated = timestamp };

    /// <summary>
    /// Creates an app summary with the given identity and processes.
    /// </summary>
    public static AppSummary Create(
        AppIdentity identity,
        ProcessSummary[] processes,
        DateTimeOffset firstSeen,
        DateTimeOffset lastHeartbeat) =>
        new()
        {
            Identity = identity,
            FirstSeen = firstSeen,
            LastHeartbeat = lastHeartbeat,
            Processes = processes
        };
}