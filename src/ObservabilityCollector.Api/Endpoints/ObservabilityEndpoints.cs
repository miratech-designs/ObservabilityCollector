using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ObservabilityCollector.Contracts.Abstractions;
using ObservabilityCollector.Contracts.Models;

namespace ObservabilityCollector.Api.Endpoints;

/// <summary>
/// Defines endpoints for the observability collector API.
/// </summary>
public static class ObservabilityEndpoints
{
    /// <summary>
    /// Maps the observability endpoints to the application.
    /// </summary>
    public static void MapObservabilityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api");

        group.MapPost("/observability", async (ObservabilityBatch? batch, IObservabilityStore store) =>
        {
            if (batch is null || batch.App is null)
            {
                return Results.BadRequest(new { error = "Batch must include a valid App identity" });
            }
            await store.SubmitAsync(batch, CancellationToken.None);
            return Results.Accepted();
        });

        group.MapGet("/apps", async (IObservabilityStore store) =>
            await store.GetAllAppsAsync(CancellationToken.None));

        group.MapGet("/apps/{appId}", async (string appId, IObservabilityStore store) =>
        {
            var app = await store.GetAppAsync(appId, CancellationToken.None);
            return app is not null ? Results.Ok(app) : Results.NotFound();
        });

        group.MapGet("/apps/{appId}/processes/{processId}", async (string appId, string processId, IObservabilityStore store) =>
        {
            var process = await store.GetProcessAsync(appId, processId, CancellationToken.None);
            return process is not null ? Results.Ok(process) : Results.NotFound();
        });

        group.MapGet("/apps/{appId}/logs", async (string appId, HttpContext context, IObservabilityStore store) =>
        {
            var processId = context.Request.Query["processId"].FirstOrDefault();
            var countStr = context.Request.Query["count"].FirstOrDefault();
            var count = int.TryParse(countStr, out var c) ? c : 100;

            return await store.GetRecentLogsAsync(appId, processId, count, CancellationToken.None);
        });

        group.MapGet("/apps/{appId}/metrics/{metricName}", async (HttpContext context, string appId, string metricName, IObservabilityStore store) =>
        {
            var windowStr = context.Request.Query["window"].FirstOrDefault();
            var window = TimeSpan.TryParse(windowStr, out var w) ? w : TimeSpan.FromMinutes(5);

            return await store.GetMetricHistoryAsync(appId, metricName, window, null, CancellationToken.None);
        });

        group.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }));
    }
}