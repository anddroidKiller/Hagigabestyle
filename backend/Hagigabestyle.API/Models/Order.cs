namespace Hagigabestyle.API.Models;

public class Order
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string? CustomerEmail { get; set; }
    public string? ShippingAddress { get; set; }
    public string? City { get; set; }
    public ShippingMethod ShippingMethod { get; set; } = ShippingMethod.Delivery;
    public decimal SubtotalAmount { get; set; }
    public decimal PromotionDiscountAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? CouponCode { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string? TranzilaTransactionId { get; set; }
    public string? Notes { get; set; }
    public string PublicToken { get; set; } = string.Empty;
    public bool StockReserved { get; set; }
    public bool AcceptedCancellationPolicy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}

public enum OrderStatus
{
    Pending,
    Paid,
    Processing,
    Ready,
    Shipped,
    Delivered,
    Cancelled
}

public enum ShippingMethod
{
    Pickup,
    Delivery
}
