using Microsoft.AspNetCore.SignalR;

namespace ObservabilityCollector.Host.Hubs;

/// <summary>
/// SignalR hub for real-time observability updates.
/// </summary>
public class ObservabilityHub : Hub
{
    /// <summary>
    /// Joins a group for a specific application.
    /// </summary>
    /// <param name="appId">The application ID to subscribe to.</param>
    public async Task SubscribeToApp(string appId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"app:{appId}");
    }

    /// <summary>
    /// Subscribes to all application updates.
    /// </summary>
    public async Task SubscribeAll()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "all");
    }

    /// <summary>
    /// Unsubscribes from all groups.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "all");
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "app:*");
        await base.OnDisconnectedAsync(exception);
    }
}