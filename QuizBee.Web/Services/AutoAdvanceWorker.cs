namespace QuizBee.Web.Services;

public sealed class AutoAdvanceWorker(
    IServiceScopeFactory scopeFactory,
    IGameBroadcastService broadcasts,
    ILogger<AutoAdvanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var games = scope.ServiceProvider.GetRequiredService<IGameService>();
                var changedPins = await games.ProcessDueAutoAdvanceAsync(stoppingToken);
                foreach (var pin in changedPins)
                {
                    await broadcasts.BroadcastSnapshotsAsync(pin, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Automatic quiz progression worker failed.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
        }
    }
}
