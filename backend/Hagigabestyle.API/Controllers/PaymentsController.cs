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

        _logger.LogInformation("Tranzila callback received for order {OrderId}", callbackData.GetValueOrDefault("orderId"));

        if (!_tranzilaService.VerifyCallbackSecret(callbackData))
        {
            _logger.LogWarning("Tranzila callback rejected: invalid secret");
            return Unauthorized();
        }

        var isSuccess = _tranzilaService.VerifyCallback(callbackData);

        if (callbackData.TryGetValue("orderId", out var orderIdStr) && int.TryParse(orderIdStr, out var orderId))
        {
            if (isSuccess)
            {
                callbackData.TryGetValue("ConfirmationCode", out var confirmationCode);
                decimal? paidAmount = null;
                if (callbackData.TryGetValue("sum", out var sumStr) && decimal.TryParse(sumStr, out var sum))
                    paidAmount = sum;

                var newlyPaid = await _orderService.RecordSuccessfulPaymentAsync(
                    orderId, confirmationCode, "system:tranzila", "Tranzila Callback", paidAmount);
                if (newlyPaid)
                {
                    _logger.LogInformation("Payment confirmed for order {OrderId}", orderId);
                    _orderNotifications.SendOrderConfirmationInBackground(orderId);
                }
            }
            else
            {
                var order = await _orderService.GetByIdAsync(orderId);
                if (order?.Status == nameof(OrderStatus.Pending))
                    await _orderService.UpdateStatusAsync(orderId, OrderStatus.Cancelled, "system:tranzila", "Tranzila Callback");
            }
        }

        return Ok();
    }

    /// <summary>
    /// Serves a small HTML page that redirects the browser to the Hyp Pay checkout.
    /// Using an intermediary HTML page instead of a 302 redirect ensures the Hyp payment
    /// page loads cleanly (some payment pages don't render properly after 302 or SPA redirects).
    /// </summary>
    [HttpGet("hyp-go/{orderId}")]
    public async Task<IActionResult> HypGo(int orderId, [FromQuery] string? token, CancellationToken cancellationToken)
    {
        var order = await _orderService.GetPublicByIdAsync(orderId, token);
        if (order == null)
            return NotFound();

        var frontendBase = (_configuration["HypPay:FrontendBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
        var tokenQuery = Uri.EscapeDataString(token ?? "");

        if (order.Status == nameof(Models.OrderStatus.Paid))
            return Redirect($"{frontendBase}/order-confirmation/{orderId}?payment=success&token={tokenQuery}");

        if (order.Status != nameof(Models.OrderStatus.Pending))
            return Redirect($"{frontendBase}/order-confirmation/{orderId}?payment=failed&token={tokenQuery}");

        string paymentUrl;
        try
        {
            paymentUrl = await _hypPayService.CreatePaymentPageUrlAsync(
                orderId,
                order.TotalAmount,
                order.CustomerName,
                order.CustomerEmail,
                order.CustomerPhone,
                order.ShippingAddress,
                order.City,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create Hyp payment URL for order {OrderId}", orderId);
            return Redirect($"{frontendBase}/order-confirmation/{orderId}?payment=failed&token={tokenQuery}");
        }

        var escapedUrl = System.Text.Encodings.Web.JavaScriptEncoder.Default.Encode(paymentUrl);
        var htmlUrl = System.Net.WebUtility.HtmlEncode(paymentUrl);

        var html = $$"""
            <!DOCTYPE html>
            <html dir="rtl" lang="he">
            <head>
                <meta charset="UTF-8">
                <meta http-equiv="refresh" content="0;url={{htmlUrl}}">
                <title>מעבר לתשלום</title>
                <style>
                    body { display:flex; justify-content:center; align-items:center; min-height:100vh; margin:0;
                           font-family:sans-serif; background:#fafafa; color:#333; text-align:center; }
                    .wrap { padding:40px; }
                    .spinner { width:40px; height:40px; border:4px solid #e0e0e0; border-top-color:#c9a54e;
                               border-radius:50%; animation:spin 0.8s linear infinite; margin:0 auto 20px; }
                    @keyframes spin { to { transform:rotate(360deg); } }
                    a { color:#c9a54e; }
                </style>
            </head>
            <body>
                <div class="wrap">
                    <div class="spinner"></div>
                    <p>מעביר לדף תשלום מאובטח...</p>
                    <noscript><p><a href="{{htmlUrl}}">לחץ כאן למעבר לתשלום</a></p></noscript>
                </div>
                <script>window.location.replace("{{escapedUrl}}");</script>
            </body>
            </html>
            """;

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        return Content(html, "text/html; charset=utf-8");
    }

    /// <summary>
    /// Success URL target after Hyp Pay checkout. Verifies the transaction server-side and redirects to the storefront.
    /// Configure this URL in the Hyp Pay portal (e.g. https://your-api-host/api/payments/hyp-return).
    /// </summary>
    [HttpGet("hyp-return")]
    public async Task<IActionResult> HypReturn(CancellationToken cancellationToken)
    {
        var query = Request.QueryString.Value?.TrimStart('?') ?? "";
        var redirectParams = HypPayService.ParseQueryString(query);
        redirectParams.TryGetValue("Order", out var orderIdStr);
        int.TryParse(orderIdStr, out var orderId);
        _logger.LogInformation(
            "Hyp payment return received for order {OrderId}, CCode {CCode}",
            orderId,
            redirectParams.GetValueOrDefault("CCode"));

        var frontendBase = (_configuration["HypPay:FrontendBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
        var publicToken = orderId > 0 ? await _orderService.GetPublicTokenAsync(orderId) : null;
        var tokenQuery = string.IsNullOrEmpty(publicToken) ? "" : $"&token={Uri.EscapeDataString(publicToken)}";
        var fallbackPath = orderId > 0 ? $"/order-confirmation/{orderId}" : "/";

        var paymentClaimedSuccess = redirectParams.GetValueOrDefault("CCode") == "0";
        var verified = paymentClaimedSuccess && await _hypPayService.VerifyPaymentRedirectAsync(query, cancellationToken);

        decimal? paidAmount = null;
        if (redirectParams.TryGetValue("Amount", out var amountStr) && decimal.TryParse(amountStr, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount))
            paidAmount = amount;

        var newlyPaid = false;
        if (orderId > 0 && verified)
        {
            redirectParams.TryGetValue("Id", out var hypTransactionId);
            newlyPaid = await _orderService.RecordSuccessfulPaymentAsync(
                orderId, hypTransactionId, "system:hyp", "Hyp Pay", paidAmount);
            if (newlyPaid)
                _orderNotifications.SendOrderConfirmationInBackground(orderId);
        }

        var orderAfter = orderId > 0 ? await _orderService.GetByIdAsync(orderId) : null;
        if (verified && orderAfter == null)
            _logger.LogError("Verified Hyp payment for missing order {OrderId}", orderId);
        var paid = newlyPaid || orderAfter?.Status == nameof(Models.OrderStatus.Paid);
        var paymentQuery = paid ? "success" : "failed";
        return Redirect($"{frontendBase}{fallbackPath}?payment={paymentQuery}{tokenQuery}");
    }
}
