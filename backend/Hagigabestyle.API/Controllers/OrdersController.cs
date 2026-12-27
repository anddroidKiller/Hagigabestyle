using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly OrderService _orderService;
    private readonly TranzilaService _tranzilaService;
    private readonly HypPayService _hypPayService;
    private readonly IConfiguration _configuration;
    public OrdersController(
        OrderService orderService,
        TranzilaService tranzilaService,
        HypPayService hypPayService,
        IConfiguration configuration)
    {
        _orderService = orderService;
        _tranzilaService = tranzilaService;
        _hypPayService = hypPayService;
        _configuration = configuration;
    }

    [EnableRateLimiting("public-write")]
    [HttpPost]
    public async Task<ActionResult<CreateOrderResultDto>> Create([FromBody] CreateOrderDto dto)
    {
        CreateOrderResultDto result;
        try
        {
            result = await _orderService.CreateAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        var provider = _configuration["Payments:Provider"] ?? "Hyp";
        if (provider.Equals("Tranzila", StringComparison.OrdinalIgnoreCase))
        {
            result.PaymentUrl = _tranzilaService.GeneratePaymentUrl(result.OrderId, result.TotalAmount, dto.CustomerEmail);
        }
        else
        {
            result.PaymentUrl = $"/api/payments/hyp-go/{result.OrderId}?token={Uri.EscapeDataString(result.PublicToken)}";
        }

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetById(int id, [FromQuery] string? token)
    {
        var order = await _orderService.GetPublicByIdAsync(id, token);
        return order == null ? NotFound() : Ok(order);
    }

    [HttpGet("{id}/receipt")]
    public async Task<IActionResult> GetReceipt(int id, [FromQuery] string? token, [FromServices] PdfService pdfService)
    {
        var order = await _orderService.GetPublicByIdAsync(id, token);
        if (order == null || !IsPaidOrLater(order.Status))
            return NotFound();

        var pdf = pdfService.GenerateReceiptPdf(order);
        return File(pdf, "application/pdf", $"order-{id}-receipt.pdf");
    }

    private static bool IsPaidOrLater(string status) =>
        status is nameof(OrderStatus.Paid)
            or nameof(OrderStatus.Processing)
            or nameof(OrderStatus.Ready)
            or nameof(OrderStatus.Shipped)
            or nameof(OrderStatus.Delivered);
}
