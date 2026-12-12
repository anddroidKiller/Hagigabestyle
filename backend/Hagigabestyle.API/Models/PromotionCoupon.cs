namespace Hagigabestyle.API.Models;

public class PromotionCoupon
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int DiscountPercent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UsedAt { get; set; }
    public int? OrderId { get; set; }
    public int? NewsletterSubscriberId { get; set; }

    public NewsletterSubscriber? NewsletterSubscriber { get; set; }
    public Order? Order { get; set; }
}