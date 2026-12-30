namespace Hagigabestyle.API.DTOs;

public class SiteSettingsDto
{
    public bool IsMaintenanceMode { get; set; }
    public decimal MinDeliveryOrderAmount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal FreeShippingMinAmount { get; set; }
    public decimal MinPickupOrderAmount { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdateMaintenanceDto
{
    public bool IsMaintenanceMode { get; set; }
}

public class UpdateCheckoutSettingsDto
{
    public decimal MinDeliveryOrderAmount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal FreeShippingMinAmount { get; set; }
    public decimal MinPickupOrderAmount { get; set; }
}
