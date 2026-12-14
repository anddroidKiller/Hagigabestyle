using Microsoft.AspNetCore.Mvc;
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
            result.PaymentUrl = await _hypPayService.CreatePaymentPageUrlAsync(
                result.OrderId,
                result.TotalAmount,
                dto.CustomerName,
                dto.CustomerEmail,
                dto.CustomerPhone,
                dto.ShippingAddress,
                dto.City);
        }

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetById(int id)
    {
        var order = await _orderService.GetByIdAsync(id);
        return order == null ? NotFound() : Ok(order);
    }

    [HttpGet("{id}/receipt")]
    public async Task<IActionResult> GetReceipt(int id, [FromServices] PdfService pdfService)
    {
        var order = await _orderService.GetByIdAsync(id);
        if (order == null || !string.Equals(order.Status, nameof(OrderStatus.Paid), StringComparison.OrdinalIgnoreCase))
            return NotFound();

        var pdf = pdfService.GenerateReceiptPdf(order);
        return File(pdf, "application/pdf", $"order-{id}-receipt.pdf");
    }
}
