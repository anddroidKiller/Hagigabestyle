using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly CategoryService _categoryService;
    private readonly ProductService _productService;
    private readonly PackageService _packageService;
    private readonly OrderService _orderService;
    private readonly PdfService _pdfService;
    private readonly SiteSettingsService _siteSettingsService;
    private readonly PromotionPopupService _promotionPopupService;
    private readonly PromotionDealService _promotionDealService;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;

    public AdminController(
        AuthService authService,
        CategoryService categoryService,
        ProductService productService,
        PackageService packageService,
        OrderService orderService,
        PdfService pdfService,
        SiteSettingsService siteSettingsService,
        PromotionPopupService promotionPopupService,
        PromotionDealService promotionDealService,
        IWebHostEnvironment env,
        IConfiguration config)
    {
        _authService = authService;
        _categoryService = categoryService;
        _productService = productService;
        _packageService = packageService;
        _orderService = orderService;
        _pdfService = pdfService;
        _siteSettingsService = siteSettingsService;
        _promotionPopupService = promotionPopupService;
        _promotionDealService = promotionDealService;
        _env = env;
        _config = config;
    }

    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResultDto>> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);
        return result == null ? Unauthorized(new { message = "שם משתמש או סיסמה שגויים" }) : Ok(result);
    }

    // Dashboard
    [Authorize(Roles = "Admin")]
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> GetDashboard()
    {
        return await _orderService.GetDashboardAsync();
    }

    // Categories CRUD
    [Authorize(Roles = "Admin")]
    [HttpGet("categories")]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories()
    {
        return await _categoryService.GetAllAsync(activeOnly: false);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("categories")]
    public async Task<ActionResult<CategoryDto>> CreateCategory([FromBody] CreateCategoryDto dto)
    {
        return await _categoryService.CreateAsync(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("categories/{id}")]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(int id, [FromBody] UpdateCategoryDto dto)
    {
        var result = await _categoryService.UpdateAsync(id, dto);
        return result == null ? NotFound() : Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("categories/{id}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        try
        {
            return await _categoryService.DeleteAsync(id) ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("images")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<UploadImageResultDto>> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "לא נבחר קובץ." });

        var check = await ImageFileGuard.ValidateAsync(file);
        if (!check.Ok)
            return BadRequest(new { message = check.Error });

        var uploadsDir = UserUploadStorage.GetAdminImageUploadDirectory(_config, _env);
        Directory.CreateDirectory(uploadsDir);

        var ext = check.Extension;
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using (var stream = System.IO.File.Create(fullPath))
            await file.CopyToAsync(stream);

        return Ok(new UploadImageResultDto { Url = $"{UserUploadStorage.AdminImageUrlPrefix}/{fileName}" });
    }

    // Products CRUD
    [Authorize(Roles = "Admin")]
    [HttpGet("products")]
    public async Task<ActionResult<List<ProductDto>>> GetProducts([FromQuery] int? categoryId)
    {
        return await _productService.GetAllAsync(categoryId, activeOnly: false, includeInternal: true);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("products")]
    public async Task<ActionResult<ProductDto>> CreateProduct([FromBody] CreateProductDto dto)
    {
        try
        {
            return await _productService.CreateAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("products/{id}")]
    public async Task<ActionResult<ProductDto>> UpdateProduct(int id, [FromBody] UpdateProductDto dto)
    {
        try
        {
            var result = await _productService.UpdateAsync(id, dto);
            return result == null ? NotFound() : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("products/{id}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        try
        {
            return await _productService.DeleteAsync(id) ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("products/{id}/inventory")]
    public async Task<ActionResult<ProductDto>> UpdateInventory(int id, [FromBody] UpdateInventoryDto dto)
    {
        var result = await _productService.UpdateInventoryAsync(id, dto);
        return result == null ? NotFound() : Ok(result);
    }

    // Packages CRUD
    [Authorize(Roles = "Admin")]
    [HttpGet("packages")]
    public async Task<ActionResult<List<PackageDto>>> GetPackages()
    {
        return await _packageService.GetAllAsync(activeOnly: false);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("packages")]
    public async Task<ActionResult<PackageDto>> CreatePackage([FromBody] CreatePackageDto dto)
    {
        try
        {
            return await _packageService.CreateAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("packages/{id}")]
    public async Task<ActionResult<PackageDto>> UpdatePackage(int id, [FromBody] UpdatePackageDto dto)
    {
        try
        {
            var result = await _packageService.UpdateAsync(id, dto);
            return result == null ? NotFound() : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("packages/{id}")]
    public async Task<IActionResult> DeletePackage(int id)
    {
        try
        {
            return await _packageService.DeleteAsync(id) ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // Orders
    [Authorize(Roles = "Admin")]
    [HttpGet("orders")]
    public async Task<ActionResult<List<OrderDto>>> GetOrders()
    {
        return await _orderService.GetAllAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        var order = await _orderService.GetAdminByIdAsync(id);
        return order == null ? NotFound() : Ok(order);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("orders/{id}/status")]
    public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusDto dto)
    {
        if (!await _orderService.IsAdminVisibleAsync(id))
            return NotFound();

        var username = User.Identity?.Name ?? "unknown";
        var fullName = User.FindFirstValue(ClaimTypes.GivenName) ?? username;
        try
        {
            var ok = await _orderService.UpdateStatusAsync(id, dto.Status, username, fullName);
            return ok ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/pick-list")]
    public async Task<ActionResult<List<PickListItemDto>>> GetOrderPickList(int id)
    {
        if (!await _orderService.IsAdminVisibleAsync(id))
            return NotFound();

        var items = await _orderService.GetPickListAsync(id);
        return items == null ? NotFound() : Ok(items);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("orders/{id}/pick-progress")]
    public async Task<IActionResult> SaveOrderPickProgress(int id, [FromBody] SavePickProgressDto dto)
    {
        if (!await _orderService.IsAdminVisibleAsync(id))
            return NotFound();

        try
        {
            var ok = await _orderService.SavePickProgressAsync(id, dto.ProductId, dto.PickedQuantity);
            return ok ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("orders/{id}/complete-picking")]
    public async Task<IActionResult> CompleteOrderPicking(int id)
    {
        if (!await _orderService.IsAdminVisibleAsync(id))
            return NotFound();

        var username = User.Identity?.Name ?? "unknown";
        var fullName = User.FindFirstValue(ClaimTypes.GivenName) ?? username;
        try
        {
            var ok = await _orderService.CompletePickingAsync(id, username, fullName);
            return ok ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/history")]
    public async Task<ActionResult<List<OrderStatusHistoryDto>>> GetOrderHistory(int id)
    {
        if (!await _orderService.IsAdminVisibleAsync(id))
            return NotFound();

        return await _orderService.GetStatusHistoryAsync(id);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("orders/{id}")]
    public async Task<ActionResult<OrderDto>> UpdateOrder(int id, [FromBody] UpdateOrderDto dto)
    {
        try
        {
            if (!await _orderService.IsAdminVisibleAsync(id))
                return NotFound();

            var updated = await _orderService.UpdateAsync(id, dto);
            if (updated == null) return NotFound();
            return updated;
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/receipt")]
    public async Task<IActionResult> GetOrderReceipt(int id)
    {
        var order = await _orderService.GetAdminByIdAsync(id);
        if (order == null) return NotFound();
        var pdf = _pdfService.GenerateReceiptPdf(order);
        return File(pdf, "application/pdf", $"receipt-{id}.pdf");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/invoice")]
    public async Task<IActionResult> GetOrderInvoice(int id)
    {
        var order = await _orderService.GetAdminByIdAsync(id);
        if (order == null) return NotFound();
        var pdf = _pdfService.GenerateInvoicePdf(order);
        return File(pdf, "application/pdf", $"invoice-{id}.pdf");
    }

    // Site settings (maintenance mode)
    [Authorize(Roles = "Admin")]
    [HttpGet("site-settings")]
    public async Task<ActionResult<SiteSettingsDto>> GetSiteSettings()
    {
        return await _siteSettingsService.GetAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("site-settings/maintenance")]
    public async Task<ActionResult<SiteSettingsDto>> SetMaintenance([FromBody] UpdateMaintenanceDto dto)
    {
        return await _siteSettingsService.SetMaintenanceAsync(dto.IsMaintenanceMode);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("site-settings/checkout")]
    public async Task<ActionResult<SiteSettingsDto>> SetCheckoutSettings([FromBody] UpdateCheckoutSettingsDto dto)
    {
        try
        {
            return await _siteSettingsService.SetCheckoutSettingsAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("promotion-popup")]
    public async Task<ActionResult<PromotionPopupDto>> GetPromotionPopup()
    {
        return await _promotionPopupService.GetAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("promotion-popup")]
    public async Task<ActionResult<PromotionPopupDto>> UpdatePromotionPopup([FromBody] UpdatePromotionPopupDto dto)
    {
        return await _promotionPopupService.UpdateAsync(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("newsletter-subscribers")]
    public async Task<ActionResult<List<NewsletterSubscriberDto>>> GetNewsletterSubscribers()
    {
        return await _promotionPopupService.ListSubscribersAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("promotion-coupons")]
    public async Task<ActionResult<List<PromotionCouponDto>>> GetPromotionCoupons(
        [FromServices] CouponService couponService)
    {
        return await couponService.ListCouponsAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("promotion-deals")]
    public async Task<ActionResult<List<PromotionDealDto>>> GetPromotionDeals()
    {
        return await _promotionDealService.ListAsync();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("promotion-deals")]
    public async Task<ActionResult<PromotionDealDto>> CreatePromotionDeal([FromBody] SavePromotionDealDto dto)
    {
        try
        {
            return await _promotionDealService.CreateAsync(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("promotion-deals/{id}")]
    public async Task<ActionResult<PromotionDealDto>> UpdatePromotionDeal(int id, [FromBody] SavePromotionDealDto dto)
    {
        try
        {
            var updated = await _promotionDealService.UpdateAsync(id, dto);
            return updated == null ? NotFound() : Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("promotion-deals/{id}")]
    public async Task<IActionResult> DeletePromotionDeal(int id)
    {
        return await _promotionDealService.DeleteAsync(id) ? NoContent() : NotFound();
    }
}
