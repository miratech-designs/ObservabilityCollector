using System.Collections.Concurrent;
using System.Threading;
using ObservabilityCollector.Contracts.Abstractions;
using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Core.Storage;

/// <summary>
/// In-memory store for observability data using ring buffers for bounded history.
/// Thread-safe for concurrent reads and writes.
/// </summary>
public sealed class InMemoryObservabilityStore : IObservabilityStore
{
    private readonly StoreOptions _options;
    private readonly ConcurrentDictionary<string, AppState> _apps = new();
    private long _totalBatchesSubmitted;
    private readonly DateTimeOffset _startupTime = DateTimeOffset.UtcNow;

    public InMemoryObservabilityStore(StoreOptions? options = null)
    {
        _options = options ?? new StoreOptions();
    }

    public async Task SubmitAsync(ObservabilityBatch batch, CancellationToken cancellationToken = default)
    {
        if (batch is null)
            throw new ArgumentNullException(nameof(batch));

        if (!batch.HasData)
            return;

        // Normalize the app identity
        var appIdentity = batch.App.AppId != null
            ? new AppIdentity
            {
                AppId = batch.App.AppId,
                AppName = string.IsNullOrEmpty(batch.App.AppName) ? batch.App.AppName : batch.App.AppName,
                InstanceId = batch.App.InstanceId,
                MachineName = batch.App.MachineName
            }
            : batch.App;

        // Get or create app state
        var appState = _apps.GetOrAdd(appIdentity.AppId, id => new AppState(appIdentity, _options));

        // Update the app state
        appState.SubmitBatch(batch);

        // Update total batches count
        Interlocked.Increment(ref _totalBatchesSubmitted);
    }

    public Task<AppSummary[]> GetAllAppsAsync(CancellationToken cancellationToken = default)
    {
        var apps = _apps.Values
            .Where(a => DateTimeOffset.UtcNow - a.LastHeartbeat < _options.HeartbeatTimeout)
            .Select(a => a.ToSummary())
            .OrderByDescending(a => a.LastHeartbeat)
            .ToArray();

        return Task.FromResult(apps);
    }

    public Task<AppSummary?> GetAppAsync(string appId, CancellationToken cancellationToken = default)
    {
        if (_apps.TryGetValue(appId, out var appState))
        {
            return Task.FromResult<AppSummary?>(appState.ToSummary());
        }

        return Task.FromResult<AppSummary?>(null);
    }

    public Task<ProcessDetail?> GetProcessAsync(string appId, string processId, CancellationToken cancellationToken = default)
    {
        if (!_apps.TryGetValue(appId, out var appState))
            return Task.FromResult<ProcessDetail?>(null);

        if (!appState.Processes.TryGetValue(processId, out var processState))
            return Task.FromResult<ProcessDetail?>(null);

        var summary = appState.ToSummary();
        var process = processState.ToSummary();

        // Get recent logs for this process from app-level logs
        var recentLogs = appState.Logs.GetLatest(100)
            .Where(l => l.ProcessId == processId)
            .ToArray();

        var detail = new ProcessDetail
        {
            App = appState.Identity,
            ProcessId = process.ProcessId,
            ProcessName = process.ProcessName,
            Status = process.Status,
            PercentComplete = process.PercentComplete,
            CurrentStep = process.CurrentStep,
            StartedAt = process.StartedAt,
            CompletedAt = process.CompletedAt,
            RecentLogs = recentLogs,
            Metrics = Array.Empty<MetricSample>()
        };

        return Task.FromResult<ProcessDetail?>(detail);
    }

    public Task<LogEntry[]> GetRecentLogsAsync(string appId, string? processId = null, int count = 100, CancellationToken cancellationToken = default)
    {
        if (!_apps.TryGetValue(appId, out var appState))
            return Task.FromResult(Array.Empty<LogEntry>());

        var logs = appState.Logs.ToArrayNewestFirst(count);

        if (processId != null)
        {
            logs = logs.Where(l => l.ProcessId == processId).Take(count).ToArray();
        }

        return Task.FromResult(logs);
    }

    public Task<MetricSample[]> GetMetricHistoryAsync(
        string appId,
        string metricName,
        TimeSpan window,
        string? processId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_apps.TryGetValue(appId, out var appState))
            return Task.FromResult(Array.Empty<MetricSample>());

        var cutoff = DateTimeOffset.UtcNow - window;
        var samples = appState.Metrics.GetLatest(10_000)
            .Where(s => s.Timestamp >= cutoff && s.MetricName == metricName)

            .OrderBy(s => s.Timestamp)
            .ToArray();

        return Task.FromResult(samples);
    }

    public Task<int> CleanupAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTimeOffset.UtcNow - maxAge;
        var appsToRemove = _apps.Values
            .Where(a => a.LastHeartbeat < cutoff)
            .Select(a => a.Identity.AppId)
            .ToList();

        foreach (var appId in appsToRemove)
        {
            _apps.TryRemove(appId, out _);
        }

        return Task.FromResult(appsToRemove.Count);
    }

    /// <summary>
    /// Gets the total number of batches submitted since startup.
    /// </summary>
    public long TotalBatchesSubmitted => _totalBatchesSubmitted;

    /// <summary>
    /// Gets the number of applications currently being tracked.
    /// </summary>
    public int AppCount => _apps.Count;

    /// <summary>
    /// Clears all stored data. Use primarily for testing.
    /// </summary>
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        _apps.Clear();
        _totalBatchesSubmitted = 0;
        return Task.CompletedTask;
    }
}