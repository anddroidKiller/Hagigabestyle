using Microsoft.AspNetCore.Mvc;
using Hagigabestyle.API.Models;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly TranzilaService _tranzilaService;
    private readonly HypPayService _hypPayService;
    private readonly OrderService _orderService;
    private readonly IConfiguration _configuration;
    private readonly OrderNotificationService _orderNotifications;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        TranzilaService tranzilaService,
        HypPayService hypPayService,
        OrderService orderService,
        IConfiguration configuration,
        OrderNotificationService orderNotifications,
        ILogger<PaymentsController> logger)
    {
        _tranzilaService = tranzilaService;
        _hypPayService = hypPayService;
        _orderService = orderService;
        _configuration = configuration;
        _orderNotifications = orderNotifications;
        _logger = logger;
    }

    [HttpPost("tranzila-callback")]
    public async Task<IActionResult> TranzilaCallback()
    {
        var form = await Request.ReadFormAsync();
        var callbackData = form.ToDictionary(x => x.Key, x => x.Value.ToString());

        _logger.LogInformation("Tranzila callback received: {@Data}", callbackData);

        var isSuccess = _tranzilaService.VerifyCallback(callbackData);

        if (callbackData.TryGetValue("orderId", out var orderIdStr) && int.TryParse(orderIdStr, out var orderId))
        {
            if (isSuccess)
            {
                callbackData.TryGetValue("ConfirmationCode", out var confirmationCode);
                var newlyPaid = await _orderService.RecordSuccessfulPaymentAsync(
                    orderId, confirmationCode, "system:tranzila", "Tranzila Callback");
                if (newlyPaid)
                {
                    _logger.LogInformation("Payment confirmed for order {OrderId}, confirmation: {Code}", orderId, confirmationCode);
                    _orderNotifications.SendOrderConfirmationInBackground(orderId);
                }
            }
            else
            {
                await _orderService.UpdateStatusAsync(orderId, OrderStatus.Cancelled, "system:tranzila", "Tranzila Callback");
            }
        }

        return Ok();
    }

    /// <summary>
    /// Server-side redirect to Hyp Pay checkout page.
    /// The browser navigates here (not directly to Hyp) so the payment page loads as a clean browser navigation.
    /// </summary>
    [HttpGet("hyp-go/{orderId}")]
    public async Task<IActionResult> HypGo(int orderId, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetByIdAsync(orderId);
        if (order == null)
            return NotFound();

        if (order.Status == nameof(Models.OrderStatus.Paid))
        {
            var frontendBase = (_configuration["HypPay:FrontendBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
            return Redirect($"{frontendBase}/order-confirmation/{orderId}?payment=success");
        }

        var paymentUrl = await _hypPayService.CreatePaymentPageUrlAsync(
            orderId,
            order.TotalAmount,
            order.CustomerName,
            order.CustomerEmail,
            order.CustomerPhone,
            order.ShippingAddress,
            order.City,
            cancellationToken);

        return Redirect(paymentUrl);
    }

    /// <summary>
    /// Success URL target after Hyp Pay checkout. Verifies the transaction server-side and redirects to the storefront.
    /// Configure this URL in the Hyp Pay portal (e.g. https://your-api-host/api/payments/hyp-return).
    /// </summary>
    [HttpGet("hyp-return")]
    public async Task<IActionResult> HypReturn(CancellationToken cancellationToken)
    {
        var query = Request.QueryString.Value?.TrimStart('?') ?? "";
        _logger.LogInformation("Hyp payment return received: {Query}", query);

        var redirectParams = HypPayService.ParseQueryString(query);
        redirectParams.TryGetValue("Order", out var orderIdStr);
        int.TryParse(orderIdStr, out var orderId);

        var frontendBase = (_configuration["HypPay:FrontendBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
        var fallbackPath = orderId > 0 ? $"/order-confirmation/{orderId}" : "/";

        var paymentClaimedSuccess = redirectParams.GetValueOrDefault("CCode") == "0";
        var verified = paymentClaimedSuccess && await _hypPayService.VerifyPaymentRedirectAsync(query, cancellationToken);

        if (orderId > 0 && verified)
        {
            redirectParams.TryGetValue("Id", out var hypTransactionId);
            var newlyPaid = await _orderService.RecordSuccessfulPaymentAsync(
                orderId, hypTransactionId, "system:hyp", "Hyp Pay");
            if (newlyPaid)
                _orderNotifications.SendOrderConfirmationInBackground(orderId);
        }

        var paymentQuery = verified ? "success" : "failed";
        return Redirect($"{frontendBase}{fallbackPath}?payment={paymentQuery}");
    }
}
