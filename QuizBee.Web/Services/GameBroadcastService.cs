using Microsoft.AspNetCore.SignalR;
using QuizBee.Web.Hubs;

namespace QuizBee.Web.Services;

public interface IGameBroadcastService
{
    Task BroadcastSnapshotsAsync(string pin, CancellationToken cancellationToken = default);
}

public sealed class GameBroadcastService(IHubContext<GameHub> hub, IServiceScopeFactory scopeFactory) : IGameBroadcastService
{
    public async Task BroadcastSnapshotsAsync(string pin, CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var games = scope.ServiceProvider.GetRequiredService<IGameService>();
        var hostSnapshot = await games.GetSnapshotAsync(pin, SnapshotAudience.Host, cancellationToken);
        var guestSnapshot = await games.GetSnapshotAsync(pin, SnapshotAudience.Guest, cancellationToken);
        var displaySnapshot = await games.GetSnapshotAsync(pin, SnapshotAudience.Display, cancellationToken);
        await Task.WhenAll(
            hub.Clients.Group(GameGroups.Host(pin)).SendAsync("StateChanged", hostSnapshot, cancellationToken),
            hub.Clients.Group(GameGroups.Guest(pin)).SendAsync("StateChanged", guestSnapshot, cancellationToken),
            hub.Clients.Group(GameGroups.Display(pin)).SendAsync("StateChanged", displaySnapshot, cancellationToken));
    }
}

public static class GameGroups
{
    public static string Host(string pin) => $"host:{pin}";
    public static string Guest(string pin) => $"guest:{pin}";
    public static string Display(string pin) => $"display:{pin}";
}
