using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// A metric sample recorded from a monitored application.
/// </summary>
public record MetricSample
{
    /// <summary>The application identity.</summary>
    public required AppIdentity App { get; init; }

    /// <summary>Process ID that produced this metric.</summary>
    public required string ProcessId { get; init; }

    /// <summary>Name of the metric (e.g., "customers.processed", "processing.time.ms").</summary>
    public required string MetricName { get; init; }

    /// <summary>The metric value.</summary>
    public required double Value { get; init; }

    /// <summary>The type of metric.</summary>
    public MetricType Type { get; init; }

    /// <summary>UTC timestamp when this sample was recorded.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Optional tags for dimensional metrics (e.g., {"batch": "42", "region": "us-east"}).
    /// </summary>
    public IReadOnlyDictionary<string, string> Tags { get; init; } = new Dictionary<string, string>();

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public MetricSample WithTimestamp(DateTimeOffset timestamp) => this with { Timestamp = timestamp };

    public static MetricSample CreateCounter(AppIdentity app, string processId, string metricName, double value, IReadOnlyDictionary<string, string>? tags = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            MetricName = metricName,
            Value = value,
            Type = MetricType.Counter,
            Tags = tags ?? new Dictionary<string, string>()
        };

    public static MetricSample CreateGauge(AppIdentity app, string processId, string metricName, double value, IReadOnlyDictionary<string, string>? tags = null) =>
        new()
        {
            App = app,
            ProcessId = processId,
            MetricName = metricName,
            Value = value,
            Type = MetricType.Gauge,
            Tags = tags ?? new Dictionary<string, string>()
        };
}