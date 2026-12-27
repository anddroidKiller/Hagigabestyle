using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/promotion-popup")]
public class PromotionPopupController : ControllerBase
{
    private readonly PromotionPopupService _service;

    public PromotionPopupController(PromotionPopupService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<PromotionPopupDto>> Get()
    {
        return await _service.GetAsync();
    }

    [EnableRateLimiting("public-write")]
    [HttpPost("subscribe")]
    public async Task<ActionResult<NewsletterSubscriberDto>> Subscribe([FromBody] NewsletterSubscribeDto dto)
    {
        try
        {
            return await _service.SubscribeAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}