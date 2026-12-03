using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Contracts.Abstractions;

/// <summary>
/// Interface for storing and querying observability data.
/// Implementations manage in-memory state and optional persistence.
/// </summary>
public interface IObservabilityStore
{
    /// <summary>
    /// Submit a batch of observability data.
    /// Should be idempotent for duplicate batches.
    /// </summary>
    /// <param name="batch">The batch to store.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the batch is stored.</returns>
    Task SubmitAsync(ObservabilityBatch batch, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get summaries for all monitored applications.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Array of app summaries, oldest first.</returns>
    Task<AppSummary[]> GetAllAppsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get summary for a specific application.
    /// </summary>
    /// <param name="appId">The application ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The app summary, or null if not found.</returns>
    Task<AppSummary?> GetAppAsync(string appId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get detailed information about a specific process.
    /// </summary>
    /// <param name="appId">The application ID.</param>
    /// <param name="processId">The process ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Process detail, or null if not found.</returns>
    Task<ProcessDetail?> GetProcessAsync(string appId, string processId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent log entries for an application or process.
    /// </summary>
    /// <param name="appId">The application ID.</param>
    /// <param name="processId">Optional process ID to filter by.</param>
    /// <param name="count">Maximum number of entries to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Array of log entries, newest first.</returns>
    Task<LogEntry[]> GetRecentLogsAsync(string appId, string? processId = null, int count = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get metric samples for a specific metric over a time window.
    /// </summary>
    /// <param name="appId">The application ID.</param>
    /// <param name="metricName">The metric name.</param>
    /// <param name="window">Time window to query.</param>
    /// <param name="processId">Optional process ID to filter by.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Array of metric samples, oldest first.</returns>
    Task<MetricSample[]> GetMetricHistoryAsync(
        string appId,
        string metricName,
        TimeSpan window,
        string? processId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clean up data for applications that haven't reported in a while.
    /// </summary>
    /// <param name="maxAge">Maximum age before cleanup.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Number of apps cleaned up.</returns>
    Task<int> CleanupAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears all stored data. Use primarily for testing.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ClearAsync(CancellationToken cancellationToken = default);
}