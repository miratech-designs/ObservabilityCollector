using System.Collections.Concurrent;
using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Core.Storage;

/// <summary>
/// Mutable state for a single application.
/// Tracks all processes and history for one app.
/// </summary>
public sealed class AppState
{
    private readonly StoreOptions _options;
    private readonly object _lock = new();

    public AppIdentity Identity { get; }
    public DateTimeOffset FirstSeen { get; }
    public DateTimeOffset LastHeartbeat { get; private set; }

    public ConcurrentDictionary<string, ProcessState> Processes { get; } = new();

    // Ring buffers for history (using public types for API compatibility)
    public RingBuffer<LogEntry> Logs { get; }
    public RingBuffer<MetricSample> Metrics { get; }

    public AppState(AppIdentity identity, StoreOptions options)
    {
        Identity = identity;
        _options = options;
        FirstSeen = DateTimeOffset.UtcNow;
        LastHeartbeat = FirstSeen;

        Logs = new RingBuffer<LogEntry>(options.MaxLogsPerApp);
        Metrics = new RingBuffer<MetricSample>(options.MaxMetricsPerApp);
    }

    public void SubmitBatch(ObservabilityBatch batch)
    {
        lock (_lock)
        {
            LastHeartbeat = DateTimeOffset.UtcNow;
        }

        // Process progress updates (thread-safe via ProcessState)
        foreach (var progress in batch.Progress ?? Array.Empty<ProgressUpdate>())
        {
            var processState = Processes.GetOrAdd(progress.ProcessId,
                id => new ProcessState(id, progress.ProcessName));

            processState.Update(progress);
        }

        // Process logs
        foreach (var log in batch.Logs ?? Array.Empty<LogEntry>())
        {
            Logs.Add(log);

            // Update process log count if it exists
            if (Processes.TryGetValue(log.ProcessId, out var processState))
            {
                processState.IncrementLogCount(log.Level);
            }
        }

        // Process metrics
        foreach (var metric in batch.Metrics ?? Array.Empty<MetricSample>())
        {
            Metrics.Add(metric);
        }
    }

    public AppSummary ToSummary()
    {
        lock (_lock)
        {
            var processes = Processes.Values
                .Select(p => p.ToSummary())
                .OrderByDescending(p => p.LastUpdated)
                .ToArray();

            return new AppSummary
            {
                Identity = Identity,
                FirstSeen = FirstSeen,
                LastHeartbeat = LastHeartbeat,
                Processes = processes
            };
        }
    }
}