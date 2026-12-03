using ObservabilityCollector.Contracts.Models;
using ObservabilityCollector.Core.Storage;
using ObservabilityCollector.Contracts.Abstractions;
using Xunit;

namespace ObservabilityCollector.Core.Tests;

public class InMemoryStoreTests
{
    private IObservabilityStore CreateStore() => new InMemoryObservabilityStore();

    [Fact]
    public async Task SubmitAsync_AddsAppAndProcesses()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var progress = ProgressUpdate.Running(app, "test-process", "Test Process", 50, "Processing");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { progress } };

        // Act
        await store.SubmitAsync(batch);

        // Assert
        var apps = await store.GetAllAppsAsync();
        Assert.Single(apps);
        Assert.Equal("TestApp", apps[0].Identity.AppName);
        Assert.Equal(1, ((InMemoryObservabilityStore)store).AppCount);
    }

    [Fact]
    public async Task GetAllAppsAsync_ReturnsEmptyWhenNoApps()
    {
        // Arrange
        var store = CreateStore();

        // Act
        var apps = await store.GetAllAppsAsync();

        // Assert
        Assert.Empty(apps);
    }

    [Fact]
    public async Task GetAppAsync_ExistingApp_ReturnsApp()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var batch = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { ProgressUpdate.Running(app, "p1", "Process 1", 50, "Step 1") }
        };
        await store.SubmitAsync(batch);

        // Act
        var result = await store.GetAppAsync(app.AppId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(app.AppId, result.Identity.AppId);
    }

    [Fact]
    public async Task GetAppAsync_NonExistingApp_ReturnsNull()
    {
        // Arrange
        var store = CreateStore();

        // Act
        var result = await store.GetAppAsync("nonexistent");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetProcessAsync_ExistingProcess_ReturnsProcess()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var progress = ProgressUpdate.Completed(app, "process-1", "Test Process", 100, "Done");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { progress } };
        await store.SubmitAsync(batch);

        // Act
        var process = await store.GetProcessAsync(app.AppId, "process-1");

        // Assert
        Assert.NotNull(process);
        Assert.Equal("process-1", process.ProcessId);
        Assert.Equal("Test Process", process.ProcessName);
        Assert.Equal(ProgressStatus.Completed, process.Status);
        Assert.Equal(100, process.PercentComplete);
    }

    [Fact]
    public async Task SubmitAsync_WithLogs_AddsLogs()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var log = LogEntry.Info(app, "process-1", "Test log message");
        var batch = new ObservabilityBatch { App = app, Logs = new[] { log } };

        // Act
        await store.SubmitAsync(batch);

        // Assert
        var logs = await store.GetRecentLogsAsync(app.AppId, "process-1", 100);
        Assert.Single(logs);
        Assert.Equal("Test log message", logs[0].Message);
    }

    [Fact]
    public async Task SubmitAsync_WithMetrics_AddsMetrics()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var metric = MetricSample.CreateCounter(app, "process-1", "records.processed", 1000);
        var batch = new ObservabilityBatch { App = app, Metrics = new[] { metric } };

        // Act
        await store.SubmitAsync(batch);

        // Assert
        var metrics = await store.GetMetricHistoryAsync(app.AppId, "records.processed", TimeSpan.FromMinutes(5));
        Assert.Single(metrics);
        Assert.Equal(1000, metrics[0].Value);
    }

    [Fact]
    public async Task SubmitAsync_MultipleBatches_UpdatesHeartbeat()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");

        // Act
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
        await store.SubmitAsync(batch1);
        await Task.Delay(10); // Small delay
        await store.SubmitAsync(batch2);

        // Assert
        var typedStore = (InMemoryObservabilityStore)store;
        Assert.Equal(2, typedStore.TotalBatchesSubmitted);
        var apps = await store.GetAllAppsAsync();
        Assert.True(apps[0].LastHeartbeat > apps[0].FirstSeen);
    }

    [Fact]
    public async Task GetRecentLogsAsync_Limit_WorksCorrectly()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var logs = Enumerable.Range(1, 150)
            .Select(i => LogEntry.Info(app, "process-1", $"Log message {i}"))
            .ToArray();
        var batch = new ObservabilityBatch { App = app, Logs = logs };
        await store.SubmitAsync(batch);

        // Act
        var result = await store.GetRecentLogsAsync(app.AppId, null, 100);

        // Assert
        Assert.Equal(100, result.Length);
        // Should get the newest 100 logs
        Assert.Equal("Log message 150", result[0].Message);
    }

    [Fact]
    public async Task CleanupAsync_RemovesStaleApps()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var batch = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { ProgressUpdate.Running(app, "p1", "Process 1", 50, "Step 1") }
        };
        await store.SubmitAsync(batch);

        // Act - cleanup immediate (timeout = 0)
        var removed = await store.CleanupAsync(TimeSpan.Zero);

        // Assert
        Assert.Equal(1, removed);
        Assert.Equal(0, ((InMemoryObservabilityStore)store).AppCount);
    }

    [Fact]
    public async Task SubmitAsync_NullBatch_Throws()
    {
        // Arrange
        var store = CreateStore();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.SubmitAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task SubmitAsync_EmptyBatch_DoesNotAddApp()
    {
        // Arrange
        var store = CreateStore();
        var app = AppIdentity.CreateDefault("TestApp");
        var batch = new ObservabilityBatch { App = app }; // Empty

        // Act
        await store.SubmitAsync(batch);

        // Assert
        Assert.Equal(0, ((InMemoryObservabilityStore)store).AppCount);
    }
}