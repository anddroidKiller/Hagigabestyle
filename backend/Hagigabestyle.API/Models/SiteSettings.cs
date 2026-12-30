namespace Hagigabestyle.API.Models;

/// <summary>
/// Singleton row (Id=1) holding site-wide toggles such as maintenance mode.
/// </summary>
public class SiteSettings
{
    public int Id { get; set; } = 1;
    public bool IsMaintenanceMode { get; set; }
    /// <summary>Minimum merchandise total (after discount) required for delivery orders.</summary>
    public decimal MinDeliveryOrderAmount { get; set; }
    /// <summary>Flat delivery fee added to delivery orders.</summary>
    public decimal DeliveryFee { get; set; }
    /// <summary>Merchandise total (after discount) at which delivery becomes free. Minimum 99.</summary>
    public decimal FreeShippingMinAmount { get; set; } = 99m;
    /// <summary>Minimum merchandise total (after discount) required for pickup orders.</summary>
    public decimal MinPickupOrderAmount { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
