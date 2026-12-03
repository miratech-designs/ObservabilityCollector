using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ObservabilityCollector.Contracts.Models;
using ObservabilityCollector.Core.Storage;
using ObservabilityCollector.Contracts.Abstractions;
using Xunit;

namespace ObservabilityCollector.Api.Tests;

/// <summary>
/// Integration tests for the observability API endpoints.
/// </summary>
public class ObservabilityEndpointsTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly HttpClient _client;
    private readonly IObservabilityStore _store;

    public ObservabilityEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
        _store = factory.Services.GetRequiredService<IObservabilityStore>();
    }

    public void Dispose()
    {
        _store.ClearAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        // Arrange & Act
        var response = await _client.GetAsync("/api/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.Equal("healthy", content.status);
    }

    private record HealthResponse(string status, DateTimeOffset timestamp);

    [Fact]
    public async Task GetAllApps_ReturnsEmptyArray_WhenNoAppsSubmitted()
    {
        // Arrange & Act
        await _store.ClearAsync();
        var response = await _client.GetAsync("/api/apps");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var apps = await response.Content.ReadFromJsonAsync<AppSummary[]>();
        Assert.Empty(apps!);
    }

    [Fact]
    public async Task SubmitObservabilityBatch_AddsAppAndReturnsAccepted()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("TestApp");
        var progress = ProgressUpdate.Running(app, "test-process", "Test Process", 50, "Processing");
        var batch = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { progress }
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/observability", batch);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        // Verify app was added
        var appsResponse = await _client.GetAsync("/api/apps");
        var apps = await appsResponse.Content.ReadFromJsonAsync<AppSummary[]>();
        Assert.Single(apps!);
        Assert.Equal(app.AppId, apps[0].Identity.AppId);
    }

    [Fact]
    public async Task SubmitObservabilityBatch_InvalidBatch_ReturnsBadRequest()
    {
        // Arrange
        var invalidBatch = new { App = (object?)null };

        // Act
        var response = await _client.PostAsJsonAsync("/api/observability", invalidBatch);

        // Assert - should fail due to missing App
        Assert.NotEqual(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task SubmitObservabilityBatch_EmptyBatch_ReturnsAccepted_ButDoesNotAddApp()
    {
        // Arrange - empty batch (has App but no data)
        var app = AppIdentity.CreateDefault("EmptyApp");
        var batch = new ObservabilityBatch { App = app };

        // Act
        var response = await _client.PostAsJsonAsync("/api/observability", batch);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        // Verify app was NOT added (empty batches don't register)
        var appsResponse = await _client.GetAsync("/api/apps");
        var apps = await appsResponse.Content.ReadFromJsonAsync<AppSummary[]>();
        Assert.Empty(apps!);
    }

    [Fact]
    public async Task GetApp_ExistingApp_ReturnsApp()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("ExistingApp");
        var progress = ProgressUpdate.Running(app, "p1", "Process 1", 50, "Step 1");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { progress } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var appDetail = await response.Content.ReadFromJsonAsync<AppSummary>();
        Assert.NotNull(appDetail);
        Assert.Equal(app.AppId, appDetail!.Identity.AppId);
        Assert.Single(appDetail.Processes);
    }

    [Fact]
    public async Task GetApp_NonExistingApp_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/apps/nonexistent");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProcess_ExistingProcess_ReturnsProcessDetail()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("ProcessTestApp");
        var progress = ProgressUpdate.Completed(app, "test-process", "Test Process", 100, "Done");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { progress } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/processes/test-process");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var process = await response.Content.ReadFromJsonAsync<ProcessDetail>();
        Assert.NotNull(process);
        Assert.Equal("test-process", process!.ProcessId);
        Assert.Equal("Test Process", process.ProcessName);
        Assert.Equal(ProgressStatus.Completed, process.Status);
        Assert.Equal(100, process.PercentComplete);
    }

    [Fact]
    public async Task GetProcess_NonExistingProcess_ReturnsNotFound()
    {
        // Arrange - first submit an app
        var app = AppIdentity.CreateDefault("NoProcessApp");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { ProgressUpdate.Running(app, "p1", "Process 1", 50, "Step") } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act - try to get non-existent process
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/processes/nonexistent");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetLogs_ReturnsEmpty_WhenNoLogsSubmitted()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("LogApp");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { ProgressUpdate.Running(app, "p1", "Process", 50, "Step") } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/logs");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var logs = await response.Content.ReadFromJsonAsync<LogEntry[]>();
        Assert.Empty(logs!);
    }

    [Fact]
    public async Task GetLogs_WithLogs_ReturnsLogs()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("LogTestApp");
        var log = LogEntry.Info(app, "process-1", "Test log message");
        var batch = new ObservabilityBatch { App = app, Logs = new[] { log } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/logs");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var logs = await response.Content.ReadFromJsonAsync<LogEntry[]>();
        Assert.Single(logs!);
        Assert.Equal("Test log message", logs[0].Message);
    }

    [Fact]
    public async Task GetLogs_WithProcessFilter_ReturnsFilteredLogs()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("FilteredLogsApp");
        var log1 = LogEntry.Info(app, "process-1", "Log for process 1");
        var log2 = LogEntry.Info(app, "process-2", "Log for process 2");
        var batch = new ObservabilityBatch { App = app, Logs = new[] { log1, log2 } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/logs?processId=process-1");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var logs = await response.Content.ReadFromJsonAsync<LogEntry[]>();
        Assert.Single(logs!);
        Assert.Equal("process-1", logs[0].ProcessId);
    }

    [Fact]
    public async Task GetLogs_WithCountParameter_ReturnsLimitedLogs()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("LimitLogsApp");
        var logs = Enumerable.Range(1, 150)
            .Select(i => LogEntry.Info(app, "process-1", $"Log message {i}"))
            .ToArray();
        var batch = new ObservabilityBatch { App = app, Logs = logs };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/logs?count=50");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LogEntry[]>();
        Assert.Equal(50, result!.Length);
    }

    [Fact]
    public async Task GetMetrics_ReturnsEmpty_WhenNoMetricsSubmitted()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("MetricApp");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { ProgressUpdate.Running(app, "p1", "Process", 50, "Step") } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/metrics/records.processed");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var metrics = await response.Content.ReadFromJsonAsync<MetricSample[]>();
        Assert.Empty(metrics!);
    }

    [Fact]
    public async Task GetMetrics_WithMetrics_ReturnsMetrics()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("MetricTestApp");
        var metric = MetricSample.CreateCounter(app, "process-1", "records.processed", 1000);
        var batch = new ObservabilityBatch { App = app, Metrics = new[] { metric } };
        await _client.PostAsJsonAsync("/api/observability", batch);

        // Act
        var response = await _client.GetAsync($"/api/apps/{app.AppId}/metrics/records.processed");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var metrics = await response.Content.ReadFromJsonAsync<MetricSample[]>();
        Assert.Single(metrics!);
        Assert.Equal(1000, metrics[0].Value);
    }

    [Fact]
    public async Task MultipleBatches_UpdateAppHeartbeat()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("HeartbeatApp");

        // Act - submit two batches
        var batch1 = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { ProgressUpdate.Running(app, "p1", "Process 1", 50, "Step 1") }
        };
        var batch2 = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { ProgressUpdate.Running(app, "p1", "Process 1", 75, "Step 2") }
        };

        await _client.PostAsJsonAsync("/api/observability", batch1);
        await Task.Delay(10); // Small delay between submissions
        await _client.PostAsJsonAsync("/api/observability", batch2);

        // Assert - verify heartbeat was updated
        var response = await _client.GetAsync($"/api/apps/{app.AppId}");
        var appDetail = await response.Content.ReadFromJsonAsync<AppSummary>();

        Assert.NotNull(appDetail);
        Assert.True(appDetail!.LastHeartbeat > appDetail.FirstSeen);
    }
}