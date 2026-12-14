using Microsoft.AspNetCore.Mvc;
using Hagigabestyle.API.DTOs;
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
    private readonly EmailService _emailService;
    private readonly IServiceScopeFactory _scopeFactory;

    public OrdersController(
        OrderService orderService,
        TranzilaService tranzilaService,
        HypPayService hypPayService,
        IConfiguration configuration,
        EmailService emailService,
        IServiceScopeFactory scopeFactory)
    {
        _orderService = orderService;
        _tranzilaService = tranzilaService;
        _hypPayService = hypPayService;
        _configuration = configuration;
        _emailService = emailService;
        _scopeFactory = scopeFactory;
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

        // Send email in background with its own DI scope
        var orderId = result.OrderId;
        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();
            var emailService = scope.ServiceProvider.GetRequiredService<EmailService>();
            var order = await orderService.GetByIdAsync(orderId);
            if (order != null)
                await emailService.SendOrderConfirmationAsync(order);
        });

        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetById(int id)
    {
        var order = await _orderService.GetByIdAsync(id);
        return order == null ? NotFound() : Ok(order);
    }
}
