namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// The execution status of a process.
/// </summary>
public enum ProgressStatus
{
    /// <summary>The process has not started yet or status is unknown.</summary>
    Unknown = 0,

    /// <summary>The process is currently running.</summary>
    Running = 1,

    /// <summary>The process completed successfully.</summary>
    Completed = 2,

    /// <summary>The process failed with an error.</summary>
    Failed = 3,

    /// <summary>The process was cancelled by the user or system.</summary>
    Cancelled = 4
}