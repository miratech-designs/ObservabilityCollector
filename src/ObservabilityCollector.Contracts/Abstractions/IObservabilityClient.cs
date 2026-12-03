using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Contracts.Abstractions;

/// <summary>
/// Client interface for submitting observability data to the collector.
/// Used by console applications to report their status.
/// </summary>
public interface IObservabilityClient
{
    /// <summary>
    /// Submit a batch of observability data.
    /// </summary>
    /// <param name="batch">The batch to submit.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the batch is submitted.</returns>
    Task SubmitAsync(ObservabilityBatch batch, CancellationToken cancellationToken = default);

    /// <summary>
    /// Submit a batch with raw HTTP content (for advanced scenarios).
    /// </summary>
    /// <param name="content">The HTTP content to send.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The HTTP response message.</returns>
    Task<HttpResponseMessage> SubmitRawAsync(HttpContent content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Report progress for a process.
    /// </summary>
    /// <param name="processId">Process identifier.</param>
    /// <param name="processName">Human-readable process name.</param>
    /// <param name="percent">Completion percentage (0-100).</param>
    /// <param name="step">Current step description.</param>
    /// <param name="status">Process status.</param>
    /// <param name="properties">Optional additional properties.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ReportProgressAsync(
        string processId,
        string processName,
        double percent,
        string step,
        ProgressStatus status = ProgressStatus.Running,
        IReadOnlyDictionary<string, object>? properties = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Log a message.
    /// </summary>
    /// <param name="level">Log level.</param>
    /// <param name="message">Log message.</param>
    /// <param name="processId">Optional process identifier to associate.</param>
    /// <param name="exception">Optional exception for error logs.</param>
    /// <param name="properties">Optional additional properties.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task LogAsync(
        Microsoft.Extensions.Logging.LogLevel level,
        string message,
        string? processId = null,
        Exception? exception = null,
        object? properties = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Record a metric value.
    /// </summary>
    /// <param name="name">Metric name.</param>
    /// <param name="value">Metric value.</param>
    /// <param name="type">Metric type.</param>
    /// <param name="processId">Optional process identifier.</param>
    /// <param name="tags">Optional tags for dimensional metrics.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task MetricAsync(
        string name,
        double value,
        MetricType type = MetricType.Gauge,
        string? processId = null,
        IReadOnlyDictionary<string, string>? tags = null,
        CancellationToken cancellationToken = default);
}