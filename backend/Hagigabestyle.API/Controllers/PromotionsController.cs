using Microsoft.AspNetCore.Mvc;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/promotions")]
public class PromotionsController : ControllerBase
{
    private readonly PromotionDealService _deals;

    public PromotionsController(PromotionDealService deals) => _deals = deals;

    [HttpGet("active")]
    public async Task<ActionResult<List<PromotionDealDto>>> GetActive()
    {
        return await _deals.ListActiveAsync();
    }

    [HttpPost("quote")]
    public async Task<ActionResult<PromotionQuoteDto>> Quote([FromBody] PromotionQuoteRequestDto dto)
    {
        var items = dto.Items.Select(i => (i.ProductId, i.Quantity));
        return await _deals.QuoteAsync(items);
    }
}
