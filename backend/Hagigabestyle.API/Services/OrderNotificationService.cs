namespace Hagigabestyle.API.Services;

public class OrderNotificationService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderNotificationService> _logger;

    public OrderNotificationService(IServiceScopeFactory scopeFactory, ILogger<OrderNotificationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public void SendOrderConfirmationInBackground(int orderId)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();
                var emailService = scope.ServiceProvider.GetRequiredService<EmailService>();
                var order = await orderService.GetByIdAsync(orderId);
                if (order != null)
                    await emailService.SendOrderConfirmationAsync(order);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send order confirmation email for order {OrderId}", orderId);
            }
        });
    }
}