namespace Hagigabestyle.API.DTOs;

public class PromotionPopupDto
{
    public bool IsEnabled { get; set; }
    public string TitleHe { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string BodyHe { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? WhatsAppGroupUrl { get; set; }
    public bool ShowNewsletterSignup { get; set; }
    public int CouponDiscountPercent { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdatePromotionPopupDto
{
    public bool IsEnabled { get; set; }
    public string TitleHe { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string BodyHe { get; set; } = string.Empty;
    public string BodyEn { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? WhatsAppGroupUrl { get; set; }
    public bool ShowNewsletterSignup { get; set; } = true;
    public int CouponDiscountPercent { get; set; } = 10;
}

public class NewsletterSubscribeDto
{
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Phone { get; set; }
}

public class NewsletterSubscriberDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PromotionCouponDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int DiscountPercent { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public int? OrderId { get; set; }
}

public class ValidateCouponDto
{
    public string Code { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public string? CustomerEmail { get; set; }
}

public class ValidateCouponResultDto
{
    public bool Valid { get; set; }
    public string? Message { get; set; }
    public int DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAfterDiscount { get; set; }
}