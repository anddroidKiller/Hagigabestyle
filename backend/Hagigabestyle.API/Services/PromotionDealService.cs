using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.Services;

public class PromotionDealService
{
    private readonly AppDbContext _db;

    public PromotionDealService(AppDbContext db) => _db = db;

    public async Task<List<PromotionDealDto>> ListAsync()
    {
        var deals = await QueryDeals().OrderByDescending(d => d.CreatedAt).ToListAsync();
        return deals.Select(Map).ToList();
    }

    public async Task<List<PromotionDealDto>> ListActiveAsync()
    {
        var deals = await QueryDeals().Where(d => d.IsActive).OrderByDescending(d => d.CreatedAt).ToListAsync();
        return deals.Select(Map).ToList();
    }

    public async Task<PromotionDealDto> CreateAsync(SavePromotionDealDto dto)
    {
        var deal = new PromotionDeal();
        await ApplyAsync(deal, dto, existingId: null);
        _db.PromotionDeals.Add(deal);
        await _db.SaveChangesAsync();
        return Map(await QueryDeals().FirstAsync(d => d.Id == deal.Id));
    }

    public async Task<PromotionDealDto?> UpdateAsync(int id, SavePromotionDealDto dto)
    {
        var deal = await _db.PromotionDeals.Include(d => d.Products).FirstOrDefaultAsync(d => d.Id == id);
        if (deal == null) return null;
        await ApplyAsync(deal, dto, existingId: id);
        await _db.SaveChangesAsync();
        return Map(await QueryDeals().FirstAsync(d => d.Id == id));
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var deal = await _db.PromotionDeals.FindAsync(id);
        if (deal == null) return false;
        _db.PromotionDeals.Remove(deal);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task AttachAsync(IEnumerable<ProductDto> products)
    {
        var list = products as IList<ProductDto> ?? products.ToList();
        if (list.Count == 0) return;

        var ids = list.Select(p => p.Id).ToList();
        var links = await _db.PromotionDealProducts
            .AsNoTracking()
            .Where(p => ids.Contains(p.ProductId) && p.PromotionDeal.IsActive)
            .Select(p => new
            {
                p.ProductId,
                Promo = new ProductPromotionDto
                {
                    Id = p.PromotionDeal.Id,
                    Name = p.PromotionDeal.Name,
                    Type = p.PromotionDeal.Type.ToString(),
                    BundleSize = p.PromotionDeal.BundleSize,
                    BundlePrice = p.PromotionDeal.BundlePrice,
                    MatchMode = p.PromotionDeal.MatchMode.ToString(),
                }
            })
            .ToListAsync();

        var byProduct = links
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => g.First().Promo);

        foreach (var product in list)
        {
            if (byProduct.TryGetValue(product.Id, out var promo))
                product.Promotion = promo;
        }
    }

    public async Task<PromotionQuoteDto> QuoteAsync(IEnumerable<(int ProductId, int Quantity)> items)
    {
        var discount = await CalculateDiscountAsync(items);
        var catalog = await CatalogSubtotalAsync(items);
        return new PromotionQuoteDto
        {
            CatalogSubtotal = catalog,
            PromotionDiscount = discount,
            PayableSubtotal = catalog - discount,
        };
    }

    public async Task<decimal> CalculateDiscountAsync(IEnumerable<(int ProductId, int Quantity)> items)
    {
        var quantities = items
            .Where(i => i.ProductId > 0 && i.Quantity > 0)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        if (quantities.Count == 0) return 0;

        var productIds = quantities.Keys.ToList();
        var prices = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .ToDictionaryAsync(p => p.Id, p => p.Price);

        var deals = await _db.PromotionDeals
            .AsNoTracking()
            .Include(d => d.Products)
            .Where(d => d.IsActive)
            .ToListAsync();

        decimal discount = 0;
        var claimed = new HashSet<int>();
        foreach (var deal in deals)
        {
            var units = new List<decimal>();
            foreach (var link in deal.Products)
            {
                if (claimed.Contains(link.ProductId)) continue;
                if (!quantities.TryGetValue(link.ProductId, out var qty)) continue;
                if (!prices.TryGetValue(link.ProductId, out var price)) continue;
                for (var i = 0; i < qty; i++) units.Add(price);
            }
            if (units.Count == 0) continue;

            if (deal.MatchMode == PromotionMatchMode.SameProduct)
            {
                foreach (var group in deal.Products)
                {
                    if (claimed.Contains(group.ProductId)) continue;
                    if (!quantities.TryGetValue(group.ProductId, out var qty)) continue;
                    if (!prices.TryGetValue(group.ProductId, out var price)) continue;
                    var same = Enumerable.Repeat(price, qty).ToList();
                    discount += DiscountForUnits(same, deal);
                    claimed.Add(group.ProductId);
                }
            }
            else
            {
                discount += DiscountForUnits(units, deal);
                foreach (var link in deal.Products)
                {
                    if (quantities.ContainsKey(link.ProductId) && prices.ContainsKey(link.ProductId))
                        claimed.Add(link.ProductId);
                }
            }
        }

        return Math.Round(discount, 2, MidpointRounding.AwayFromZero);
    }

    private async Task<decimal> CatalogSubtotalAsync(IEnumerable<(int ProductId, int Quantity)> items)
    {
        var quantities = items
            .Where(i => i.ProductId > 0 && i.Quantity > 0)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        if (quantities.Count == 0) return 0;

        var ids = quantities.Keys.ToList();
        var prices = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Price);

        return quantities.Sum(kv => prices.GetValueOrDefault(kv.Key) * kv.Value);
    }

    private static decimal DiscountForUnits(List<decimal> units, PromotionDeal deal)
    {
        if (units.Count == 0) return 0;
        units.Sort((a, b) => b.CompareTo(a));

        if (deal.Type == PromotionDealType.OnePlusOne)
        {
            decimal discount = 0;
            for (var i = 1; i < units.Count; i += 2)
                discount += units[i];
            return discount;
        }

        var size = deal.BundleSize;
        var bundlePrice = deal.BundlePrice ?? 0;
        if (size < 2 || bundlePrice <= 0) return 0;

        decimal bundleDiscount = 0;
        for (var i = 0; i + size <= units.Count; i += size)
        {
            var regular = units.Skip(i).Take(size).Sum();
            if (regular > bundlePrice)
                bundleDiscount += regular - bundlePrice;
        }
        return bundleDiscount;
    }

    private async Task ApplyAsync(PromotionDeal deal, SavePromotionDealDto dto, int? existingId)
    {
        var name = dto.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new ArgumentException("נא להזין שם למבצע.");

        var productIds = dto.ProductIds.Distinct().ToList();
        if (productIds.Count == 0)
            throw new ArgumentException("יש לבחור לפחות מוצר אחד למבצע.");

        var bundleSize = dto.Type == PromotionDealType.OnePlusOne ? 2 : dto.BundleSize;
        if (dto.Type == PromotionDealType.Bundle && bundleSize is not (2 or 3))
            throw new ArgumentException("מבצע כמות יכול להיות 2 או 3 פריטים.");
        if (dto.Type == PromotionDealType.Bundle && (dto.BundlePrice is null or <= 0))
            throw new ArgumentException("נא להזין מחיר למבצע.");

        var existingCount = await _db.Products.CountAsync(p => productIds.Contains(p.Id));
        if (existingCount != productIds.Count)
            throw new ArgumentException("אחד המוצרים ברשימה לא נמצא.");

        if (dto.IsActive)
        {
            var conflict = await _db.PromotionDealProducts
                .Where(p => productIds.Contains(p.ProductId)
                            && p.PromotionDeal.IsActive
                            && (existingId == null || p.PromotionDealId != existingId))
                .Select(p => p.Product.NameHe)
                .FirstOrDefaultAsync();
            if (conflict != null)
                throw new ArgumentException($"המוצר \"{conflict}\" כבר נמצא במבצע פעיל אחר.");
        }

        deal.Name = name;
        deal.Type = dto.Type;
        deal.BundleSize = bundleSize;
        deal.BundlePrice = dto.Type == PromotionDealType.Bundle ? dto.BundlePrice : null;
        deal.MatchMode = dto.MatchMode;
        deal.IsActive = dto.IsActive;

        deal.Products.Clear();
        foreach (var productId in productIds)
            deal.Products.Add(new PromotionDealProduct { ProductId = productId });
    }

    private IQueryable<PromotionDeal> QueryDeals() =>
        _db.PromotionDeals.AsNoTracking().Include(d => d.Products).ThenInclude(p => p.Product);

    private static PromotionDealDto Map(PromotionDeal deal) => new()
    {
        Id = deal.Id,
        Name = deal.Name,
        Type = deal.Type.ToString(),
        BundleSize = deal.BundleSize,
        BundlePrice = deal.BundlePrice,
        MatchMode = deal.MatchMode.ToString(),
        IsActive = deal.IsActive,
        CreatedAt = deal.CreatedAt,
        Products = deal.Products
            .OrderBy(p => p.Product.NameHe)
            .Select(p => new PromotionDealProductDto
            {
                ProductId = p.ProductId,
                NameHe = p.Product.NameHe,
                NameEn = p.Product.NameEn,
                Barcode = p.Product.Barcode,
                Price = p.Product.Price,
            })
            .ToList(),
    };
}
