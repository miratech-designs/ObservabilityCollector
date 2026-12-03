namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// The type of metric being reported.
/// </summary>
public enum MetricType
{
    /// <summary>A monotonically increasing counter (e.g., total records processed).</summary>
    Counter = 0,

    /// <summary>A gauge value that can go up or down (e.g., current memory usage).</summary>
    Gauge = 1,

    /// <summary>A histogram of values (e.g., processing time distribution).</summary>
    Histogram = 2
}