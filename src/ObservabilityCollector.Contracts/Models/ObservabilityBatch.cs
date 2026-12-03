using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// A batch of observability data submitted from a console application to the collector.
/// </summary>
public record ObservabilityBatch
{
    /// <summary>The application identity.</summary>
    public required AppIdentity App { get; init; }

    /// <summary>
    /// Progress updates submitted in this batch.
    /// </summary>
    public IReadOnlyList<ProgressUpdate> Progress { get; init; } = Array.Empty<ProgressUpdate>();

    /// <summary>
    /// Log entries submitted in this batch.
    /// </summary>
    public IReadOnlyList<LogEntry> Logs { get; init; } = Array.Empty<LogEntry>();

    /// <summary>
    /// Metric samples submitted in this batch.
    /// </summary>
    public IReadOnlyList<MetricSample> Metrics { get; init; } = Array.Empty<MetricSample>();

    /// <summary>
    /// UTC timestamp when this batch was created by the client.
    /// Used for ordering and deduplication.
    /// </summary>
    public DateTimeOffset ClientTimestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Checksum or version for batch validation (optional used by the collector).</summary>
    public string? Checksum { get; init; }

    /// <summary>
    /// Returns the total count of items in this batch.
    /// </summary>
    public int TotalCount => Progress.Count + Logs.Count + Metrics.Count;

    /// <summary>
    /// Returns true if this batch contains any data.
    /// </summary>
    public bool HasData => TotalCount > 0;

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public ObservabilityBatch WithTimestamp(DateTimeOffset timestamp) => this with { ClientTimestamp = timestamp };

    /// <summary>
    /// Creates a new batch from individual items.
    /// </summary>
    public static ObservabilityBatch Create(
        AppIdentity app,
        IEnumerable<ProgressUpdate>? progress = null,
        IEnumerable<LogEntry>? logs = null,
        IEnumerable<MetricSample>? metrics = null) =>
        new()
        {
            App = app,
            Progress = progress?.ToArray() ?? Array.Empty<ProgressUpdate>(),
            Logs = logs?.ToArray() ?? Array.Empty<LogEntry>(),
            Metrics = metrics?.ToArray() ?? Array.Empty<MetricSample>()
        };
}