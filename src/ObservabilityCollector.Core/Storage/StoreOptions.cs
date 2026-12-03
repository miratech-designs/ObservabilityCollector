namespace ObservabilityCollector.Core.Storage;

/// <summary>
/// Configuration options for the in-memory observability store.
/// </summary>
public class StoreOptions
{
    /// <summary>
    /// Maximum number of log entries per application.
    /// Default: 10,000
    /// </summary>
    public int MaxLogsPerApp { get; set; } = 10_000;

    /// <summary>
    /// Maximum number of metric samples per application.
    /// Default: 50,000
    /// </summary>
    public int MaxMetricsPerApp { get; set; } = 50_000;

    /// <summary>
    /// Maximum number of processes tracked per application.
    /// Default: 100
    /// </summary>
    public int MaxProcessesPerApp { get; set; } = 100;

    /// <summary>
    /// Heartbeat timeout duration. Applications not seen within this time are considered stale.
    /// Default: 5 minutes
    /// </summary>
    public TimeSpan HeartbeatTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Enable periodic persistence to disk.
    /// Default: false
    /// </summary>
    public bool EnablePersistence { get; set; } = false;

    /// <summary>
    /// Directory for persisted data files.
    /// Default: "./data" or environment variable OBSERVABILITY_DATA_DIR
    /// </summary>
    public string DataDirectory { get; set; } = "./data";

    /// <summary>
    /// Interval for persistence snapshots.
    /// Default: 5 minutes
    /// </summary>
    public TimeSpan PersistenceInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Maximum age of data before cleanup.
    /// Default: 1 hour
    /// </summary>
    public TimeSpan MaxDataAge { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Maximum number of applications to keep before cleanup runs.
    /// Default: 1000
    /// </summary>
    public int MaxApplications { get; set; } = 1000;
}