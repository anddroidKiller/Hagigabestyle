namespace Hagigabestyle.API.Models;

/// <summary>Singleton row (Id=1) for the post-load promotional popup.</summary>
public class PromotionPopupSettings
{
    public int Id { get; set; } = 1;
    public bool IsEnabled { get; set; }
    public string TitleHe { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string BodyHe { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? WhatsAppGroupUrl { get; set; }
    public bool ShowNewsletterSignup { get; set; } = true;
    /// <summary>Discount percent for newsletter signup coupon (0 = do not issue).</summary>
    public int CouponDiscountPercent { get; set; } = 10;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}