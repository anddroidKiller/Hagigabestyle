namespace Hagigabestyle.API.Models;

public class PromotionDeal
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public PromotionDealType Type { get; set; } = PromotionDealType.OnePlusOne;
    public int BundleSize { get; set; } = 2;
    public decimal? BundlePrice { get; set; }
    public PromotionMatchMode MatchMode { get; set; } = PromotionMatchMode.SameProduct;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<PromotionDealProduct> Products { get; set; } = new List<PromotionDealProduct>();
}

public class PromotionDealProduct
{
    public int PromotionDealId { get; set; }
    public int ProductId { get; set; }

    public PromotionDeal PromotionDeal { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public enum PromotionDealType
{
    OnePlusOne,
    Bundle
}

public enum PromotionMatchMode
{
    SameProduct,
    Mix
}
