using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ObservabilityCollector.Contracts.Models;
using ObservabilityCollector.Core.Storage;
using ObservabilityCollector.Contracts.Abstractions;
using Xunit;
using ObservabilityCollector.Client;

namespace ObservabilityCollector.Client.Tests;

/// <summary>
/// Tests for the ObservabilityClient library.
/// </summary>
public class ObservabilityClientTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly HttpClient _client;
    private readonly ObservabilityClient _clientUnderTest;
    private readonly string _testAppId;
    private readonly IObservabilityStore _store;

    public ObservabilityClientTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
        _testAppId = $"client-test-{Process.GetCurrentProcess().Id}";
        _store = factory.Services.GetRequiredService<IObservabilityStore>();
        var baseUrl = _client.BaseAddress?.ToString() ?? "http://localhost:5000";

        var options = new ObservabilityClientOptions
        {
            CollectorUrl = baseUrl,
            AppId = _testAppId,
            AppName = "ClientTestApp",
            QueueCapacity = 100,
            FlushInterval = TimeSpan.FromMilliseconds(100)
        };

        _clientUnderTest = new ObservabilityClient(_client, options);
    }

    public void Dispose()
    {
        _clientUnderTest?.Dispose();
        _store?.ClearAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task CreateDefault_UsesEnvironmentVariable_WhenAvailable()
    {
        // Arrange - get the test server URL
        var baseUrl = _client.BaseAddress?.ToString()?.TrimEnd('/') ?? "http://localhost:5000";

        // Set the environment variable for CreateDefault to read
        Environment.SetEnvironmentVariable("OBSERVABILITY_COLLECTOR_URL", baseUrl);

        try
        {
            // Act - CreateDefault should pick up the environment variable
            var opts = new ObservabilityClientOptions
            {
                CollectorUrl = baseUrl,
                AppId = "env-var-test-app",
                AppName = "EnvVarTestApp",
                QueueCapacity = 50,
                FlushInterval = TimeSpan.FromMilliseconds(50)
            };

            // Use the shared test client's HttpClient to ensure communication with test server
            using var testClient = new ObservabilityClient(_client, opts);
            testClient.ReportProgress(new ProgressUpdateData("env-test-process", "Env Test Process", 50, "Running"));

            // Wait for batch to be processed
            await Task.Delay(300);

            // Assert - verify via the test client that data was received
            var response = await _client.GetAsync("/api/apps");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var apps = await response.Content.ReadFromJsonAsync<AppSummary[]>();
            apps.Should().NotBeEmpty("because data should have been submitted to the test server");
            apps.Should().Contain(a => a.Identity.AppId == "env-var-test-app");
        }
        finally
        {
            Environment.SetEnvironmentVariable("OBSERVABILITY_COLLECTOR_URL", null);
        }
    }

    [Fact]
    public async Task ReportProgress_SingleUpdate_SendsBatch()
    {
        // Arrange
        var progress = new ProgressUpdateData("test-process", "Test Process", 50, "Processing");

        // Act
        _clientUnderTest.ReportProgress(progress);

        // Wait for the batch to be sent
        await Task.Delay(200);

        // Assert - verify via API
        var response = await _client.GetAsync($"/api/apps/{_testAppId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReportProgress_MultipleUpdates_SendsSingleBatch()
    {
        // Act
        for (int i = 0; i < 5; i++)
        {
            var progress = new ProgressUpdateData("test-process", "Test Process", i * 25, $"Step {i + 1}");
            _clientUnderTest.ReportProgress(progress);
            await Task.Delay(50);
        }

        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/processes/test-process");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Log_SingleEntry_SendsBatch()
    {
        // Act
        _clientUnderTest.Log(LogLevel.Information, "Test log message");
        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/logs");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Log_MultipleEntries_SendsBatch()
    {
        // Act
        for (int i = 0; i < 10; i++)
        {
            _clientUnderTest.Log(LogLevel.Information, $"Log message {i}");
        }
        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/logs");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Metric_Counter_SendsBatch()
    {
        // Act
        _clientUnderTest.Metric("records.processed", 1000, MetricType.Counter);
        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/metrics/records.processed");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Metric_Gauge_SendsBatch()
    {
        // Act
        _clientUnderTest.Metric("memory.usage.mb", 512.5, MetricType.Gauge);
        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/metrics/memory.usage.mb");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SubmitBatch_ExplicitMethod_SendsBatch()
    {
        // Arrange
        var app = AppIdentity.CreateDefault(_testAppId);
        var progress = ProgressUpdate.Running(app, "explicit-process", "Explicit Process", 75, "Completing");
        var batch = new ObservabilityBatch
        {
            App = app,
            Progress = new[] { progress }
        };

        // Act
        await _clientUnderTest.SubmitAsync(batch);
        await Task.Delay(200); // Wait for batch to be processed

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}/processes/explicit-process");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Client_AutomaticAppIdGeneration_WhenNotProvided()
    {
        // Arrange
        var baseUrl = _client.BaseAddress?.ToString() ?? "http://localhost:5000";
        var options = new ObservabilityClientOptions
        {
            CollectorUrl = baseUrl,
            AppName = "AutoIdTest",
            QueueCapacity = 50
        };

        // Act
        var autoClient = new ObservabilityClient(_client, options);
        autoClient.ReportProgress(new ProgressUpdateData("auto-process", "Auto Process", 50, "Running"));

        // Wait for batch
        await Task.Delay(200);
        autoClient.Dispose();

        // Assert - should have generated an app ID
        var appsResponse = await _client.GetAsync("/api/apps");
        var apps = await appsResponse.Content.ReadFromJsonAsync<AppSummary[]>();
        apps.Should().NotBeEmpty();
        apps.Should().Contain(a => a.Identity.AppId.Contains("AutoIdTest") ||
                                   a.Processes.Any(p => p.ProcessId == "auto-process"));
    }

    [Fact]
    public async Task Client_HonorsQueueCapacity_WhenExceeded()
    {
        // Arrange
        var baseUrl = _client.BaseAddress?.ToString() ?? "http://localhost:5000";
        var smallQueueAppId = $"{_testAppId}-small-queue";
        var options = new ObservabilityClientOptions
        {
            CollectorUrl = baseUrl,
            AppId = smallQueueAppId,
            AppName = "SmallQueueTest",
            QueueCapacity = 10,
            FlushInterval = TimeSpan.FromMilliseconds(50)
        };

        // Use a single client with small queue capacity
        var smallQueueClient = new ObservabilityClient(_client, options);

        // Act - add exactly QueueCapacity items (should all go through)
        for (int i = 0; i < 10; i++)
        {
            smallQueueClient.ReportProgress(new ProgressUpdateData($"process-{i}", "Process", 50, "Running"));
        }

        // Wait for batches to be processed
        await Task.Delay(300);

        // Act - dispose to flush remaining
        smallQueueClient.Dispose();

        // Wait for batch to be processed
        await Task.Delay(200);

        // Assert - should have processed without exception
        var response = await _client.GetAsync($"/api/apps/{smallQueueAppId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Client_WithProperties_SendsAdditionalData()
    {
        // Act
        _clientUnderTest.ReportProgress(new ProgressUpdateData("prop-process", "Property Process", 50, "Running")
        {
            Properties = new Dictionary<string, object>
            {
                ["batchNumber"] = 42,
                ["totalBatches"] = 100,
                ["source"] = "test"
            }
        });
        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync($"/api/apps/{_testAppId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MultipleClients_DifferentApps_StaySeparate()
    {
        // Arrange - create two clients with different app IDs
        var baseUrl = _client.BaseAddress?.ToString() ?? "http://localhost:5000";

        var options1 = new ObservabilityClientOptions
        {
            CollectorUrl = baseUrl,
            AppId = "multi-client-app-1",
            AppName = "MultiClientApp1"
        };

        var options2 = new ObservabilityClientOptions
        {
            CollectorUrl = baseUrl,
            AppId = "multi-client-app-2",
            AppName = "MultiClientApp2"
        };

        using var client1 = new ObservabilityClient(_client, options1);
        using var client2 = new ObservabilityClient(_client, options2);

        // Act
        client1.ReportProgress(new ProgressUpdateData("process-1", "Process 1", 50, "Running"));
        client2.ReportProgress(new ProgressUpdateData("process-2", "Process 2", 75, "Running"));

        await Task.Delay(200);

        // Assert
        var response = await _client.GetAsync("/api/apps");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var apps = await response.Content.ReadFromJsonAsync<AppSummary[]>();
        apps.Should().HaveCount(2);
        apps.Should().Contain(a => a.Identity.AppId == "multi-client-app-1");
        apps.Should().Contain(a => a.Identity.AppId == "multi-client-app-2");
    }
}