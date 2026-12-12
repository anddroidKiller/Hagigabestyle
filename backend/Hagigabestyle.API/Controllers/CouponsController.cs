using Microsoft.AspNetCore.Mvc;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/coupons")]
public class CouponsController : ControllerBase
{
    private readonly CouponService _couponService;

    public CouponsController(CouponService couponService) => _couponService = couponService;

    [HttpPost("validate")]
    public async Task<ActionResult<ValidateCouponResultDto>> Validate([FromBody] ValidateCouponDto dto)
    {
        return await _couponService.ValidateAsync(dto);
    }
}