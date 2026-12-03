using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Core.Storage;

/// <summary>
/// Mutable state for a single process.
/// </summary>
public sealed class ProcessState
{
    private readonly object _lock = new();

    public string ProcessId { get; }
    public string ProcessName { get; private set; }
    public ProgressStatus Status { get; private set; }
    public double PercentComplete { get; private set; }
    public string CurrentStep { get; private set; }
    public DateTimeOffset StartedAt { get; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public long LogCount { get; private set; }
    public long ErrorCount { get; private set; }
    public IReadOnlyDictionary<string, object>? Properties { get; private set; }
    public DateTimeOffset LastUpdated { get; private set; }

    public ProcessState(string processId, string processName)
    {
        ProcessId = processId ?? throw new ArgumentNullException(nameof(processId));
        ProcessName = processName ?? throw new ArgumentNullException(nameof(processName));
        StartedAt = DateTimeOffset.UtcNow;
        Status = ProgressStatus.Unknown;
        PercentComplete = 0;
        CurrentStep = "Initializing";
        LastUpdated = StartedAt;
        Properties = new Dictionary<string, object>();
    }

    public void Update(ProgressUpdate update)
    {
        lock (_lock)
        {
            ProcessName = update.ProcessName;
            PercentComplete = update.PercentComplete;
            CurrentStep = update.CurrentStep;
            Status = update.Status;
            Properties = update.Properties;
            LastUpdated = DateTimeOffset.UtcNow;

            if (update.Status == ProgressStatus.Completed || update.Status == ProgressStatus.Failed || update.Status == ProgressStatus.Cancelled)
            {
                CompletedAt = DateTimeOffset.UtcNow;
            }
        }
    }

    public ProcessSummary ToSummary()
    {
        lock (_lock)
        {
            return ProcessSummary.Create(
                ProcessId,
                ProcessName,
                Status,
                PercentComplete,
                CurrentStep,
                StartedAt,
                CompletedAt,
                LogCount,
                ErrorCount,
                LastUpdated
            );
        }
    }

    public void IncrementLogCount(LogLevel level)
    {
        lock (_lock)
        {
            LogCount++;
            if (level >= LogLevel.Error)
            {
                ErrorCount++;
            }
        }
    }

    public void IncrementErrorCount()
    {
        lock (_lock)
        {
            ErrorCount++;
            LogCount++;
        }
    }
}