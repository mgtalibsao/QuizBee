using Microsoft.AspNetCore.SignalR;
using QuizBee.Web.Services;

namespace QuizBee.Web.Hubs;

public sealed class GameHub(IGameService games, ClientRateLimiter limiter, IGameBroadcastService broadcasts) : Hub
{
    public async Task JoinGame(string pin, string nickname, string? reconnectToken = null)
    {
        try
        {
            limiter.Check($"join:{Context.ConnectionId}", 5, TimeSpan.FromMinutes(1));
            JoinResultDto result;
            if (!string.IsNullOrWhiteSpace(reconnectToken))
            {
                try { result = await games.ReconnectAsync(pin, reconnectToken, Context.ConnectionId); }
                catch (InvalidOperationException) { result = await games.JoinAsync(pin, nickname, Context.ConnectionId); }
            }
            else
            {
                result = await games.JoinAsync(pin, nickname, Context.ConnectionId);
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.Guest(pin));
            await Clients.Caller.SendAsync("Joined", result);
            await BroadcastPlayerCountAsync(pin, result.Snapshot.PlayerCount, result.Snapshot.ConnectedPlayerCount);
        }
        catch (InvalidOperationException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task WatchGame(string pin)
    {
        try
        {
            EnsureHost();
            limiter.Check($"watch-host:{Context.ConnectionId}", 10, TimeSpan.FromMinutes(1));
            await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.Host(pin));
            await Clients.Caller.SendAsync("StateChanged", await games.GetSnapshotAsync(pin, SnapshotAudience.Host));
        }
        catch (InvalidOperationException ex) { throw new HubException(ex.Message); }
    }

    public async Task WatchDisplay(string pin)
    {
        try
        {
            limiter.Check($"watch-display:{Context.ConnectionId}", 10, TimeSpan.FromMinutes(1));
            await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.Display(pin));
            await Clients.Caller.SendAsync("StateChanged", await games.GetSnapshotAsync(pin, SnapshotAudience.Display));
        }
        catch (InvalidOperationException ex) { throw new HubException(ex.Message); }
    }

    public async Task SubmitAnswer(string pin, int answerOptionId)
    {
        try
        {
            limiter.Check($"answer:{Context.ConnectionId}", 4, TimeSpan.FromSeconds(2));
            var receipt = await games.SubmitAnswerAsync(pin, Context.ConnectionId, answerOptionId);
            await Clients.Caller.SendAsync("AnswerAccepted", receipt);
            await Clients.Group(GameGroups.Host(pin)).SendAsync("AnswerCountChanged", await games.GetAnswerCountAsync(pin));
        }
        catch (InvalidOperationException ex) { throw new HubException(ex.Message); }
    }

    public Task StartGame(string pin) => HostAction(pin, games.StartAsync);
    public Task CloseQuestion(string pin) => HostAction(pin, games.CloseQuestionAsync);
    public Task ShowLeaderboard(string pin) => HostAction(pin, games.ShowLeaderboardAsync);
    public Task NextQuestion(string pin) => HostAction(pin, games.NextQuestionAsync);
    public Task AdvancePresentation(string pin) => HostAction(pin, games.AdvancePresentationAsync);
    public Task SetJoinLock(string pin, bool isLocked) => HostAction(pin, (value, _) => games.SetJoinLockAsync(value, isLocked));
    public Task RevealFastestGuest(string pin) => HostAction(pin, games.RevealFastestGuestAsync);
    public Task RevealTopThreeFastest(string pin) => HostAction(pin, games.RevealTopThreeFastestAsync);
    public Task SkipQuestionWinnerReveal(string pin) => HostAction(pin, games.SkipQuestionWinnerRevealAsync);
    public Task SetScoreboardVisibility(string pin, bool isVisible) => HostAction(pin, (value, _) => games.SetScoreboardVisibilityAsync(value, isVisible));
    public Task SetAutoAdvancePaused(string pin, bool isPaused) => HostAction(pin, (value, _) => games.SetAutoAdvancePausedAsync(value, isPaused));
    public Task SetAnswerChartVisibility(string pin, bool isVisible) => HostAction(pin, (value, _) => games.SetAnswerChartVisibilityAsync(value, isVisible));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var result = await games.DisconnectAsync(Context.ConnectionId);
        if (result is not null) await BroadcastPlayerCountAsync(result.Pin, null, result.ConnectedPlayerCount);
        await base.OnDisconnectedAsync(exception);
    }

    private async Task HostAction(string pin, Func<string, CancellationToken, Task<GameSnapshotDto>> action)
    {
        try
        {
            EnsureHost();
            await action(pin, Context.ConnectionAborted);
            await broadcasts.BroadcastSnapshotsAsync(pin, Context.ConnectionAborted);
        }
        catch (InvalidOperationException ex) { throw new HubException(ex.Message); }
    }

    private Task BroadcastPlayerCountAsync(string pin, int? total, int connected) =>
        Task.WhenAll(
            Clients.Group(GameGroups.Host(pin)).SendAsync("PlayerCountChanged", total, connected),
            Clients.Group(GameGroups.Guest(pin)).SendAsync("PlayerCountChanged", total, connected),
            Clients.Group(GameGroups.Display(pin)).SendAsync("PlayerCountChanged", total, connected));

    private void EnsureHost()
    {
        if (Context.User?.IsInRole("Admin") != true && Context.User?.IsInRole("Host") != true)
            throw new HubException("Host authorization is required.");
    }

}
