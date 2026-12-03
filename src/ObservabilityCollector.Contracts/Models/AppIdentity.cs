using System.Diagnostics.CodeAnalysis;

namespace ObservabilityCollector.Contracts.Models;

/// <summary>
/// Unique identity of a monitored console application.
/// </summary>
public record AppIdentity
{
    /// <summary>
    /// Unique identifier for the application (typically combination of machine name and process ID).
    /// </summary>
    public required string AppId { get; init; }

    /// <summary>
    /// Human-readable name of the application.
    /// </summary>
    public required string AppName { get; init; }

    /// <summary>
    /// Optional instance identifier for load-balanced or clustered deployments.
    /// </summary>
    public string? InstanceId { get; init; }

    /// <summary>
    /// Name of the machine where the application is running.
    /// </summary>
    public string? MachineName { get; init; }

    /// <summary>
    /// Creates a new app identity from the current environment.
    /// </summary>
    public static AppIdentity CreateDefault(string appName, string? instanceId = null)
    {
        var machineName = Environment.MachineName;
        var processId = Environment.ProcessId;
        var appId = $"{machineName}-{processId}";

        return new AppIdentity
        {
            AppId = $"{appId}-{(instanceId ?? "default")}",
            AppName = appName,
            InstanceId = instanceId,
            MachineName = machineName
        };
    }

    /// <summary>
    /// Creates an app identity with explicit values.
    /// </summary>
    public static AppIdentity CreateDefault(string appId, string appName, string? instanceId = null)
    {
        var machineName = Environment.MachineName;

        return new AppIdentity
        {
            AppId = appId,
            AppName = appName,
            InstanceId = instanceId,
            MachineName = machineName
        };
    }

    [SuppressMessage("Design", "CA2225:ProvidePluralGeneratorForResourceAttributes", Justification = "Resource attribute not needed for this simple use case")]
    public override string ToString() => $"{AppName} ({AppId})";
}