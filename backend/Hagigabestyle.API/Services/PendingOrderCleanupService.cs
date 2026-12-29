namespace Hagigabestyle.API.Services;

public class PendingOrderCleanupService : BackgroundService
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PendingOrderCleanupService> _logger;

    public PendingOrderCleanupService(
        IServiceScopeFactory scopeFactory,
        ILogger<PendingOrderCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await DeleteExpiredAsync(stoppingToken);

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await DeleteExpiredAsync(stoppingToken);
    }

    private async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
            var deleted = await orders.DeleteExpiredPendingOrdersAsync(MaxAge, cancellationToken);
            if (deleted > 0)
                _logger.LogInformation("Removed {Count} unpaid pending order(s) older than 15 minutes", deleted);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete expired pending orders");
        }
    }
}
