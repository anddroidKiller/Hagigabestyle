using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.DTOs;

public class PromotionDealDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int BundleSize { get; set; }
    public decimal? BundlePrice { get; set; }
    public string MatchMode { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PromotionDealProductDto> Products { get; set; } = new();
}

public class PromotionDealProductDto
{
    public int ProductId { get; set; }
    public string NameHe { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal Price { get; set; }
}

public class SavePromotionDealDto
{
    public string Name { get; set; } = string.Empty;
    public PromotionDealType Type { get; set; } = PromotionDealType.OnePlusOne;
    public int BundleSize { get; set; } = 2;
    public decimal? BundlePrice { get; set; }
    public PromotionMatchMode MatchMode { get; set; } = PromotionMatchMode.SameProduct;
    public bool IsActive { get; set; } = true;
    public List<int> ProductIds { get; set; } = new();
}

public class PromotionQuoteRequestDto
{
    public List<PromotionQuoteItemDto> Items { get; set; } = new();
}

public class PromotionQuoteItemDto
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class PromotionQuoteDto
{
    public decimal CatalogSubtotal { get; set; }
    public decimal PromotionDiscount { get; set; }
    public decimal PayableSubtotal { get; set; }
}
