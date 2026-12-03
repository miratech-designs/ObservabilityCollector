using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ObservabilityCollector.Contracts.Abstractions;
using ObservabilityCollector.Contracts.Models;
using ObservabilityCollector.Host.Hubs;
using ObservabilityCollector.Api.Endpoints;
using ObservabilityCollector.Core.Storage;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.ListenAnyIP(5000);
    // Enable HTTPS if certificates are available
    // serverOptions.ListenAnyIP(5001, listenOptions =>
    // {
    //     listenOptions.UseHttps("cert.pfx", "password");
    // });
});

// Configure JSON options
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.WriteIndented = false;
});

// Add services
builder.Services.AddSingleton<IObservabilityStore, InMemoryObservabilityStore>();

// Add SignalR
builder.Services.AddSignalR();

// Add health checks
builder.Services.AddHealthChecks()
    .AddCheck("ObservabilityCollector", () =>
        Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());

var app = builder.Build();

// Map observability endpoints (top-level routes)
app.MapObservabilityEndpoints();

// Map SignalR hub
app.MapHub<ObservabilityHub>("/hub");


// Serve static files for web dashboard
app.UseDefaultFiles();
app.UseStaticFiles();

// Create a simple TUI/SSH server if configured
if (Environment.GetEnvironmentVariable("ENABLE_SSH") == "true")
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("SSH server is enabled. Note: SSH.NET integration would be added in a future update.");
}

app.Run();