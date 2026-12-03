using ObservabilityCollector.Contracts.Models;
using Xunit;

namespace ObservabilityCollector.Contracts.Tests;

/// <summary>
/// Tests for the <see cref="ObservabilityBatch"/> record.
/// </summary>
public class ObservabilityBatchTests
{
    [Fact]
    public void CreateBatch_WithValidData_ReturnsBatch()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("TestApp");
        var progress = ProgressUpdate.Running(app, "test-process", "Test Process", 50, "Processing");
        var log = LogEntry.Info(app, "test-process", "Test log message");
        var metric = MetricSample.CreateCounter(app, "test-process", "test.metric", 42);

        // Act
        var batch = ObservabilityBatch.Create(app, new[] { progress }, new[] { log }, new[] { metric });

        // Assert
        Assert.NotNull(batch);
        Assert.Equal(app, batch.App);
        Assert.Single(batch.Progress);
        Assert.Single(batch.Logs);
        Assert.Single(batch.Metrics);
    }

    [Fact]
    public void BatchHasData_OneProgress_ReturnsTrue()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("TestApp");
        var progress = ProgressUpdate.Running(app, "test-process", "Test Process", 50, "Processing");
        var batch = new ObservabilityBatch { App = app, Progress = new[] { progress } };

        // Act & Assert
        Assert.True(batch.HasData);
    }

    [Fact]
    public void BatchTotalCount_ReturnsCorrectCount()
    {
        // Arrange
        var app = AppIdentity.CreateDefault("TestApp");
        var batch = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { ProgressUpdate.Running(app, "p1", "p1", 50, "step") },
            Logs = new[] { LogEntry.Info(app, "p1", "log1"), LogEntry.Info(app, "p1", "log2") },
            Metrics = new[] { MetricSample.CreateCounter(app, "p1", "m1", 1) }
        };

        // Act & Assert - TotalCount = Progress (1) + Logs (2) + Metrics (1) = 4
        Assert.Equal(4, batch.TotalCount);
    }
}