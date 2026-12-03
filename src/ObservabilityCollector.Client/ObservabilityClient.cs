using System.Diagnostics;
using System.Reflection;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using ObservabilityCollector.Contracts.Abstractions;
using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Client;

/// <summary>
/// Client library for console applications to submit observability data to the collector.
/// </summary>
public sealed class ObservabilityClient : IObservabilityClient, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ObservabilityClientOptions _options;
    private readonly ILogger<ObservabilityClient>? _logger;
    private readonly Channel<ObservabilityBatch> _queue;
    private readonly CancellationTokenSource _cts;
    private readonly Task _senderTask;
    private readonly AppIdentity _appIdentity;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public ObservabilityClient(ObservabilityClientOptions options, ILogger<ObservabilityClient>? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger;
        _ownsHttpClient = true;

        if (string.IsNullOrWhiteSpace(options.CollectorUrl))
        {
            throw new ArgumentException("CollectorUrl must be specified", nameof(options.CollectorUrl));
        }

        // Use provided HttpMessageHandler or create new HttpClient
        _httpClient = options.HttpMessageHandler != null
            ? new HttpClient(options.HttpMessageHandler, disposeHandler: false)
            {
                BaseAddress = !string.IsNullOrEmpty(options.CollectorUrl) ? new Uri(options.CollectorUrl) : null,
                Timeout = TimeSpan.FromSeconds(30)
            }
            : new HttpClient
            {
                BaseAddress = new Uri(options.CollectorUrl ?? "http://localhost:5000"),
                Timeout = TimeSpan.FromSeconds(30)
            };

        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ObservabilityCollector.Client/1.0");

        // Generate AppId if not provided
        var appId = options.AppId ?? $"{Environment.MachineName}-{Process.GetCurrentProcess().Id}";
        var appName = options.AppName ?? "ConsoleApp";

        _appIdentity = AppIdentity.CreateDefault(appId, appName, Environment.UserName);

        _cts = new CancellationTokenSource();

        // Create bounded queue
        var channelOptions = new BoundedChannelOptions(options.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };
        _queue = Channel.CreateBounded<ObservabilityBatch>(channelOptions);

        // Start sender task
        _senderTask = Task.Run(SendBatchLoopAsync, _cts.Token);

        _logger?.LogInformation("ObservabilityClient initialized for app '{AppId}' with queue capacity {QueueCapacity}",
            _appIdentity.AppId, options.QueueCapacity);
    }

    /// <summary>
    /// Creates a new ObservabilityClient with a pre-configured HttpClient (useful for testing).
    /// </summary>
    /// <param name="httpClient">The HttpClient to use for HTTP requests.</param>
    /// <param name="options">Client options (AppId, AppName, QueueCapacity, etc.).</param>
    /// <param name="logger">Optional logger.</param>
    public ObservabilityClient(HttpClient httpClient, ObservabilityClientOptions options, ILogger<ObservabilityClient>? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger;
        _ownsHttpClient = false;
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

        // Only add user agent if not already present
        if (!_httpClient.DefaultRequestHeaders.Contains("User-Agent"))
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ObservabilityCollector.Client/1.0");
        }

        // Generate AppId if not provided
        var appId = options.AppId ?? $"{Environment.MachineName}-{Process.GetCurrentProcess().Id}";
        var appName = options.AppName ?? "ConsoleApp";

        _appIdentity = AppIdentity.CreateDefault(appId, appName, Environment.UserName);

        _cts = new CancellationTokenSource();

        // Create bounded queue
        var channelOptions = new BoundedChannelOptions(options.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };
        _queue = Channel.CreateBounded<ObservabilityBatch>(channelOptions);

        // Start sender task
        _senderTask = Task.Run(SendBatchLoopAsync, _cts.Token);

        _logger?.LogInformation("ObservabilityClient initialized for app '{AppId}' with queue capacity {QueueCapacity}",
            _appIdentity.AppId, options.QueueCapacity);
    }

    /// <inheritdoc/>
    public async Task SubmitAsync(ObservabilityBatch batch, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        var appBatch = batch with { App = _appIdentity };
        await _queue.Writer.WriteAsync(appBatch, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HttpResponseMessage> SubmitRawAsync(HttpContent content, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        return await _httpClient.PostAsync("api/observability", content, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ReportProgressAsync(
        string processId,
        string processName,
        double percent,
        string step,
        ProgressStatus status = ProgressStatus.Running,
        IReadOnlyDictionary<string, object>? properties = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        var update = new ProgressUpdate
        {
            App = _appIdentity,
            ProcessId = processId,
            ProcessName = processName,
            PercentComplete = percent,
            CurrentStep = step,
            Status = status,
            Timestamp = DateTimeOffset.UtcNow,
            Properties = properties
        };

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Progress = new[] { update }
        };

        _queue.Writer.TryWrite(batch);
        await Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task LogAsync(
        LogLevel level,
        string message,
        string? processId = null,
        Exception? exception = null,
        object? properties = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        var entry = CreateLogEntry(level, message, processId, exception, properties);

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Logs = new[] { entry }
        };

        _queue.Writer.TryWrite(batch);
        await Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task MetricAsync(
        string name,
        double value,
        MetricType type = MetricType.Gauge,
        string? processId = null,
        IReadOnlyDictionary<string, string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Metric name cannot be null or empty", nameof(name));

        var sample = new MetricSample
        {
            App = _appIdentity,
            ProcessId = processId ?? "default",
            MetricName = name,
            Value = value,
            Type = type,
            Tags = tags ?? new Dictionary<string, string>()
        };

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Metrics = new[] { sample }
        };

        _queue.Writer.TryWrite(batch);
        await Task.CompletedTask;
    }

    /// <summary>
    /// Reports a progress update for a process (synchronous convenience method).
    /// </summary>
    public void ReportProgress(ProgressUpdateData progress)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        var update = new ProgressUpdate
        {
            App = _appIdentity,
            ProcessId = progress.ProcessId,
            ProcessName = progress.ProcessName,
            PercentComplete = progress.PercentComplete,
            CurrentStep = progress.CurrentStep,
            Status = progress.Status,
            Timestamp = progress.Timestamp,
            Properties = progress.Properties
        };

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Progress = new[] { update }
        };

        _ = _queue.Writer.TryWrite(batch);
    }

    /// <summary>
    /// Logs a message with the specified level.
    /// </summary>
    public void Log(LogLevel level, string message, string? processId = null, Exception? exception = null, object? properties = null)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        var entry = CreateLogEntry(level, message, processId, exception, properties);

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Logs = new[] { entry }
        };

        _ = _queue.Writer.TryWrite(batch);
    }

    /// <summary>
    /// Records a metric sample with the specified value.
    /// </summary>
    public void Metric(string name, double value, MetricType type = MetricType.Gauge, string? processId = null, IReadOnlyDictionary<string, string>? tags = null)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ObservabilityClient));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Metric name cannot be null or empty", nameof(name));

        var sample = new MetricSample
        {
            App = _appIdentity,
            ProcessId = processId ?? "default",
            MetricName = name,
            Value = value,
            Type = type,
            Tags = tags ?? new Dictionary<string, string>()
        };

        var batch = new ObservabilityBatch
        {
            App = _appIdentity,
            Metrics = new[] { sample }
        };

        _ = _queue.Writer.TryWrite(batch);
    }

    private LogEntry CreateLogEntry(LogLevel level, string message, string? processId, Exception? exception, object? properties)
    {
        var propsDict = properties is not null ? ToDictionary(properties) : null;

        return level switch
        {
            LogLevel.Critical => LogEntry.Critical(_appIdentity, processId ?? "default", message, exception, propsDict),
            LogLevel.Error => LogEntry.Error(_appIdentity, processId ?? "default", message, exception, propsDict),
            LogLevel.Warning => LogEntry.Warning(_appIdentity, processId ?? "default", message, propsDict),
            LogLevel.Information => LogEntry.Info(_appIdentity, processId ?? "default", message, propsDict),
            LogLevel.Debug => LogEntry.Debug(_appIdentity, processId ?? "default", message, propsDict),
            LogLevel.Trace => new LogEntry
            {
                App = _appIdentity,
                ProcessId = processId ?? "default",
                Level = LogLevel.Trace,
                Message = message,
                Timestamp = DateTimeOffset.UtcNow,
                Properties = propsDict
            },
            _ => LogEntry.Info(_appIdentity, processId ?? "default", message, propsDict)
        };
    }

    private static Dictionary<string, object> ToDictionary(object properties)
    {
        var dict = new Dictionary<string, object>();
        foreach (var prop in properties.GetType().GetProperties())
        {
            var value = prop.GetValue(properties);
            dict[prop.Name] = value ?? "null";
        }
        return dict;
    }

    private async Task SendBatchLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var batch = await _queue.Reader.ReadAsync(_cts.Token);
                await SendBatchAsync(batch, _cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when cancelled
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in send batch loop");
        }
        finally
        {
            // Drain remaining batches
            while (_queue.Reader.TryRead(out var batch))
            {
                try
                {
                    await SendBatchAsync(batch, _cts.Token);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error sending remaining batch during shutdown");
                }
            }
        }
    }

    private async Task SendBatchAsync(ObservabilityBatch batch, CancellationToken ct)
    {
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(batch);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("api/observability", content, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger?.LogWarning("Failed to submit observability batch: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error submitting observability batch");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cts.Cancel();
        _queue.Writer.Complete();

        try
        {
            _senderTask.Wait(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _logger?.LogWarning("Timeout waiting for sender task to complete");
        }

        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
        _cts.Dispose();

        _logger?.LogInformation("ObservabilityClient disposed");
    }
}

/// <summary>
/// Options for configuring the ObservabilityClient.
/// </summary>
public class ObservabilityClientOptions
{
    /// <summary>
    /// URL of the collector service (e.g., "http://localhost:5000").
    /// </summary>
    public string? CollectorUrl { get; set; }

    /// <summary>
    /// Application ID for identification. Auto-generated if not provided.
    /// </summary>
    public string? AppId { get; set; }

    /// <summary>
    /// Human-readable application name.
    /// </summary>
    public string? AppName { get; set; }

    /// <summary>
    /// Maximum queue capacity before backpressure is applied. Default is 1000.
    /// </summary>
    public int QueueCapacity { get; set; } = 1000;

    /// <summary>
    /// Interval for automatic flush (not currently used, fire-and-forget).
    /// </summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Maximum number of retry attempts for failed submissions.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Optional HttpMessageHandler for testing purposes (e.g., WebApplicationFactory handler).
    /// </summary>
    public HttpMessageHandler? HttpMessageHandler { get; set; }
}

/// <summary>
/// Data class for progress update information.
/// </summary>
public class ProgressUpdateData
{
    public ProgressUpdateData(string processId, string processName, double percentComplete, string currentStep)
    {
        ProcessId = processId ?? throw new ArgumentNullException(nameof(processId));
        ProcessName = processName ?? throw new ArgumentNullException(nameof(processName));
        PercentComplete = percentComplete;
        CurrentStep = currentStep ?? throw new ArgumentNullException(nameof(currentStep));
    }

    public string ProcessId { get; set; }
    public string ProcessName { get; set; }
    public double PercentComplete { get; set; }
    public string CurrentStep { get; set; }
    public IReadOnlyDictionary<string, object>? Properties { get; set; }

    public ProgressStatus Status { get; set; } = ProgressStatus.Running;
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Factory methods for creating ObservabilityClient instances.
/// </summary>
public static class ObservabilityClientFactory
{
    /// <summary>
    /// Creates a default ObservabilityClient using the OBSERVABILITY_COLLECTOR_URL environment variable.
    /// </summary>
    public static ObservabilityClient CreateDefault(string? collectorUrl = null)
    {
        var options = new ObservabilityClientOptions
        {
            CollectorUrl = collectorUrl ?? Environment.GetEnvironmentVariable("OBSERVABILITY_COLLECTOR_URL") ??
                            "http://localhost:5000",
            AppName = Assembly.GetExecutingAssembly()?.GetName().Name ?? "Application"
        };

        return new ObservabilityClient(options);
    }

    /// <summary>
    /// Creates an ObservabilityClient with the specified app ID.
    /// </summary>
    public static ObservabilityClient CreateForApp(string appId, string? collectorUrl = null, string? appName = null)
    {
        var options = new ObservabilityClientOptions
        {
            CollectorUrl = collectorUrl ?? Environment.GetEnvironmentVariable("OBSERVABILITY_COLLECTOR_URL") ??
                            "http://localhost:5000",
            AppId = appId,
            AppName = appName ?? appId
        };

        return new ObservabilityClient(options);
    }
}