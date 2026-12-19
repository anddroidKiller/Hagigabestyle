using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
        _env = env;
        _config = config;
    }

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
        return await _categoryService.DeleteAsync(id) ? NoContent() : NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("images")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<UploadImageResultDto>> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "לא נבחר קובץ." });

        var contentType = file.ContentType ?? "application/octet-stream";
        if (!IsAllowedImageContentType(contentType))
            return BadRequest(new { message = "סוג קובץ לא נתמך. העלה תמונת JPG, PNG, WEBP או GIF." });

        var uploadsDir = UserUploadStorage.GetAdminImageUploadDirectory(_config, _env);
        Directory.CreateDirectory(uploadsDir);

        var ext = NormalizeImageExtension(file.FileName, contentType);
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using (var stream = System.IO.File.Create(fullPath))
            await file.CopyToAsync(stream);

        return Ok(new UploadImageResultDto { Url = $"{UserUploadStorage.AdminImageUrlPrefix}/{fileName}" });
    }

    /// <summary>
    /// Restores files using their original names so existing ImageUrl values in the database keep working.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("images/restore")]
    [RequestSizeLimit(200 * 1024 * 1024)]
    public async Task<ActionResult<RestoreImagesResultDto>> RestoreImages()
    {
        if (Request.Form.Files.Count == 0)
            return BadRequest(new { message = "לא נבחרו קבצים." });

        var uploadsDir = UserUploadStorage.GetAdminImageUploadDirectory(_config, _env);
        Directory.CreateDirectory(uploadsDir);

        var restored = new List<string>();
        var skipped = new List<string>();

        foreach (var file in Request.Form.Files)
        {
            if (file.Length == 0)
            {
                skipped.Add(file.FileName);
                continue;
            }

            if (!TryGetSafeStoredImageFileName(file.FileName, out var fileName))
            {
                skipped.Add(file.FileName);
                continue;
            }

            var contentType = file.ContentType ?? "application/octet-stream";
            if (!IsAllowedImageContentType(contentType) && !HasAllowedImageExtension(fileName))
            {
                skipped.Add(file.FileName);
                continue;
            }

            var fullPath = Path.Combine(uploadsDir, fileName);
            await using (var stream = System.IO.File.Create(fullPath))
                await file.CopyToAsync(stream);

            restored.Add($"{UserUploadStorage.AdminImageUrlPrefix}/{fileName}");
        }

        return Ok(new RestoreImagesResultDto
        {
            RestoredCount = restored.Count,
            SkippedCount = skipped.Count,
            RestoredUrls = restored,
            SkippedFiles = skipped
        });
    }

    private static bool IsAllowedImageContentType(string contentType) =>
        contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals("image/gif", StringComparison.OrdinalIgnoreCase);

    private static bool HasAllowedImageExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif";
    }

    private static string NormalizeImageExtension(string? originalFileName, string contentType)
    {
        var ext = Path.GetExtension(originalFileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(ext) || ext.Length > 8)
        {
            ext = contentType switch
            {
                "image/png" => ".png",
                "image/webp" => ".webp",
                "image/gif" => ".gif",
                _ => ".jpg"
            };
        }

        return ext.ToLowerInvariant();
    }

    private static bool TryGetSafeStoredImageFileName(string? rawName, out string fileName)
    {
        fileName = string.Empty;
        if (string.IsNullOrWhiteSpace(rawName))
            return false;

        var candidate = Path.GetFileName(rawName.Trim());
        if (string.IsNullOrEmpty(candidate) || candidate.Contains("..", StringComparison.Ordinal))
            return false;

        if (!HasAllowedImageExtension(candidate))
            return false;

        var baseName = Path.GetFileNameWithoutExtension(candidate);
        if (baseName.Length is < 8 or > 64)
            return false;

        foreach (var ch in baseName)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not '-' and not '_')
                return false;
        }

        fileName = candidate.ToLowerInvariant();
        return true;
    }

    // Products CRUD
    [Authorize(Roles = "Admin")]
    [HttpGet("products")]
    public async Task<ActionResult<List<ProductDto>>> GetProducts([FromQuery] int? categoryId)
    {
        return await _productService.GetAllAsync(categoryId, activeOnly: false);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("products")]
    public async Task<ActionResult<ProductDto>> CreateProduct([FromBody] CreateProductDto dto)
    {
        return await _productService.CreateAsync(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("products/{id}")]
    public async Task<ActionResult<ProductDto>> UpdateProduct(int id, [FromBody] UpdateProductDto dto)
    {
        var result = await _productService.UpdateAsync(id, dto);
        return result == null ? NotFound() : Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("products/{id}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        return await _productService.DeleteAsync(id) ? NoContent() : NotFound();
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
        return await _packageService.CreateAsync(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("packages/{id}")]
    public async Task<ActionResult<PackageDto>> UpdatePackage(int id, [FromBody] UpdatePackageDto dto)
    {
        var result = await _packageService.UpdateAsync(id, dto);
        return result == null ? NotFound() : Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("packages/{id}")]
    public async Task<IActionResult> DeletePackage(int id)
    {
        return await _packageService.DeleteAsync(id) ? NoContent() : NotFound();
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
        var order = await _orderService.GetByIdAsync(id);
        return order == null ? NotFound() : Ok(order);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("orders/{id}/status")]
    public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusDto dto)
    {
        var username = User.Identity?.Name ?? "unknown";
        var fullName = User.FindFirstValue(ClaimTypes.GivenName) ?? username;
        var ok = await _orderService.UpdateStatusAsync(id, dto.Status, username, fullName);
        return ok ? NoContent() : NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/history")]
    public async Task<ActionResult<List<OrderStatusHistoryDto>>> GetOrderHistory(int id)
    {
        return await _orderService.GetStatusHistoryAsync(id);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("orders/{id}")]
    public async Task<ActionResult<OrderDto>> UpdateOrder(int id, [FromBody] UpdateOrderDto dto)
    {
        try
        {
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
        var order = await _orderService.GetByIdAsync(id);
        if (order == null) return NotFound();
        var pdf = _pdfService.GenerateReceiptPdf(order);
        return File(pdf, "application/pdf", $"receipt-{id}.pdf");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("orders/{id}/invoice")]
    public async Task<IActionResult> GetOrderInvoice(int id)
    {
        var order = await _orderService.GetByIdAsync(id);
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
}
