using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.Services;

public class ProductService
{
    private readonly AppDbContext _db;
    private readonly PromotionDealService _deals;

    // A product is "hot" when MORE than this many units were sold in the trailing window.
    public const int HotThreshold = 5;
    public static readonly TimeSpan HotWindow = TimeSpan.FromDays(30);

    private static readonly OrderStatus[] _saleCountingStatuses =
    {
        OrderStatus.Paid,
        OrderStatus.Processing,
        OrderStatus.Ready,
        OrderStatus.Shipped,
        OrderStatus.Delivered,
    };

    public ProductService(AppDbContext db, PromotionDealService deals)
    {
        _db = db;
        _deals = deals;
    }

    public async Task<List<ProductDto>> GetAllAsync(int? categoryId = null, bool activeOnly = true, bool includeInternal = false)
    {
        var query = _db.Products.Include(p => p.Category).AsQueryable();
        if (activeOnly) query = query.Where(p => p.IsActive);
        if (categoryId.HasValue) query = query.Where(p => p.CategoryId == categoryId.Value);

        var products = await query
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        var ids = products.Select(p => p.Id).ToList();
        var salesByProduct = await GetMonthlySalesAsync(ids);
        var dtos = products.Select(p => MapToDto(p, salesByProduct.GetValueOrDefault(p.Id, 0), includeInternal)).ToList();
        await _deals.AttachAsync(dtos);
        return dtos;
    }

    public async Task<List<ProductDto>> GetHotAsync(int limit = 8)
    {
        var since = DateTime.UtcNow - HotWindow;

        var hotIds = await _db.OrderItems
            .Where(oi => oi.ProductId != null
                         && _saleCountingStatuses.Contains(oi.Order!.Status)
                         && oi.Order.CreatedAt >= since)
            .GroupBy(oi => oi.ProductId!.Value)
            .Select(g => new { ProductId = g.Key, Sold = g.Sum(oi => oi.Quantity) })
            .Where(x => x.Sold > HotThreshold)
            .OrderByDescending(x => x.Sold)
            .Take(limit)
            .ToListAsync();

        if (hotIds.Count == 0) return new List<ProductDto>();

        var idList = hotIds.Select(x => x.ProductId).ToList();
        var products = await _db.Products
            .Include(p => p.Category)
            .Where(p => p.IsActive && idList.Contains(p.Id))
            .ToListAsync();

        var salesLookup = hotIds.ToDictionary(x => x.ProductId, x => x.Sold);
        var dtos = products
            .OrderByDescending(p => salesLookup.GetValueOrDefault(p.Id, 0))
            .Select(p => MapToDto(p, salesLookup.GetValueOrDefault(p.Id, 0), includeInternal: false))
            .ToList();
        await _deals.AttachAsync(dtos);
        return dtos;
    }

    public async Task<ProductDto?> GetByIdAsync(int id, bool activeOnly = false, bool includeInternal = false)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (product == null) return null;
        if (activeOnly && !product.IsActive) return null;
        var sales = await GetMonthlySalesAsync(new List<int> { id });
        var dto = MapToDto(product, sales.GetValueOrDefault(id, 0), includeInternal);
        await _deals.AttachAsync(new[] { dto });
        return dto;
    }

    public async Task<List<ProductDto>> SearchAsync(string? query, int limit = 20)
    {
        var q = query?.Trim();
        if (string.IsNullOrWhiteSpace(q))
            return new List<ProductDto>();

        limit = Math.Clamp(limit, 1, 100);
        var tokens = q.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
            return new List<ProductDto>();

        var filtered = _db.Products.Include(p => p.Category).Where(p => p.IsActive);

        foreach (var token in tokens)
        {
            var pattern = $"%{EscapeLike(token)}%";
            filtered = filtered.Where(p =>
                EF.Functions.ILike(p.NameHe, pattern) ||
                EF.Functions.ILike(p.NameEn, pattern) ||
                EF.Functions.ILike(p.DescriptionHe ?? "", pattern) ||
                EF.Functions.ILike(p.DescriptionEn ?? "", pattern) ||
                EF.Functions.ILike(p.Barcode ?? "", pattern));
        }

        var candidates = await filtered.Take(250).ToListAsync();
        var ranked = candidates
            .Select(p => (Product: p, Score: ScoreProduct(p, q, tokens)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Product.NameHe.Length)
            .Take(limit)
            .Select(x => x.Product)
            .ToList();

        var ids = ranked.Select(p => p.Id).ToList();
        var sales = await GetMonthlySalesAsync(ids);
        var dtos = ranked.Select(p => MapToDto(p, sales.GetValueOrDefault(p.Id, 0), includeInternal: false)).ToList();
        await _deals.AttachAsync(dtos);
        return dtos;
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static int ScoreProduct(Product p, string query, string[] tokens)
    {
        var q = NormalizeSearchText(query);
        var nameHe = NormalizeSearchText(p.NameHe);
        var nameEn = NormalizeSearchText(p.NameEn);
        var descHe = NormalizeSearchText(p.DescriptionHe ?? "");
        var descEn = NormalizeSearchText(p.DescriptionEn ?? "");
        var barcode = NormalizeSearchText(p.Barcode ?? "");

        var score = 0;

        if (!string.IsNullOrEmpty(nameHe))
        {
            if (nameHe == q) score = Math.Max(score, 10_000);
            else if (nameHe.StartsWith(q, StringComparison.Ordinal)) score = Math.Max(score, 7_000);
            else if (nameHe.Contains(q, StringComparison.Ordinal)) score = Math.Max(score, 5_000);
        }

        if (!string.IsNullOrEmpty(nameEn))
        {
            if (nameEn == q) score = Math.Max(score, 9_500);
            else if (nameEn.StartsWith(q, StringComparison.Ordinal)) score = Math.Max(score, 6_500);
            else if (nameEn.Contains(q, StringComparison.Ordinal)) score = Math.Max(score, 4_500);
        }

        if (!string.IsNullOrEmpty(barcode) && barcode.Contains(q, StringComparison.Ordinal))
            score = Math.Max(score, 8_000);

        var tokenHits = 0;
        foreach (var token in tokens)
        {
            var t = NormalizeSearchText(token);
            if (string.IsNullOrEmpty(t)) continue;
            if (nameHe.Contains(t, StringComparison.Ordinal)
                || nameEn.Contains(t, StringComparison.Ordinal)
                || descHe.Contains(t, StringComparison.Ordinal)
                || descEn.Contains(t, StringComparison.Ordinal)
                || barcode.Contains(t, StringComparison.Ordinal))
            {
                tokenHits++;
            }
        }

        if (tokenHits == tokens.Length)
            score += 1_500 + tokenHits * 200;
        else if (tokenHits > 0)
            score += tokenHits * 100;

        if (score > 0 && (descHe.Contains(q, StringComparison.Ordinal) || descEn.Contains(q, StringComparison.Ordinal)))
            score += 300;

        return score;
    }

    private static string NormalizeSearchText(string value) =>
        value.Trim().ToLowerInvariant();

    private async Task<Dictionary<int, int>> GetMonthlySalesAsync(IReadOnlyCollection<int> productIds)
    {
        if (productIds.Count == 0) return new Dictionary<int, int>();
        var since = DateTime.UtcNow - HotWindow;

        var rows = await _db.OrderItems
            .Where(oi => oi.ProductId != null
                         && productIds.Contains(oi.ProductId.Value)
                         && _saleCountingStatuses.Contains(oi.Order!.Status)
                         && oi.Order.CreatedAt >= since)
            .GroupBy(oi => oi.ProductId!.Value)
            .Select(g => new { ProductId = g.Key, Sold = g.Sum(oi => oi.Quantity) })
            .ToListAsync();

        return rows.ToDictionary(r => r.ProductId, r => r.Sold);
    }

    public async Task<ProductDto> CreateAsync(CreateProductDto dto)
    {
        ValidateProduct(dto.Price, dto.CostPrice, dto.StockQuantityStore, dto.StockQuantityWarehouse);
        var product = new Product
        {
            NameHe = dto.NameHe,
            NameEn = dto.NameEn,
            DescriptionHe = dto.DescriptionHe,
            DescriptionEn = dto.DescriptionEn,
            Price = dto.Price,
            CostPrice = dto.CostPrice,
            Barcode = dto.Barcode,
            ImageUrl = dto.ImageUrl,
            Images = NormalizeImages(dto.Images),
            CategoryId = dto.CategoryId,
            StockQuantityStore = dto.StockQuantityStore,
            StockQuantityWarehouse = dto.StockQuantityWarehouse,
            LocationStore = string.IsNullOrWhiteSpace(dto.LocationStore) ? null : dto.LocationStore.Trim(),
            LocationWarehouse = string.IsNullOrWhiteSpace(dto.LocationWarehouse) ? null : dto.LocationWarehouse.Trim(),
            IsActive = dto.IsActive
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        await _db.Entry(product).Reference(p => p.Category).LoadAsync();

        return MapToDto(product, 0, includeInternal: true);
    }

    public async Task<ProductDto?> UpdateAsync(int id, UpdateProductDto dto)
    {
        var product = await _db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        if (product == null) return null;

        ValidateProduct(dto.Price, dto.CostPrice, dto.StockQuantityStore, dto.StockQuantityWarehouse);

        product.NameHe = dto.NameHe;
        product.NameEn = dto.NameEn;
        product.DescriptionHe = dto.DescriptionHe;
        product.DescriptionEn = dto.DescriptionEn;
        product.Price = dto.Price;
        product.CostPrice = dto.CostPrice;
        product.Barcode = dto.Barcode;
        product.ImageUrl = dto.ImageUrl;
        product.Images = NormalizeImages(dto.Images);
        product.CategoryId = dto.CategoryId;
        product.StockQuantityStore = dto.StockQuantityStore;
        product.StockQuantityWarehouse = dto.StockQuantityWarehouse;
        product.LocationStore = string.IsNullOrWhiteSpace(dto.LocationStore) ? null : dto.LocationStore.Trim();
        product.LocationWarehouse = string.IsNullOrWhiteSpace(dto.LocationWarehouse) ? null : dto.LocationWarehouse.Trim();
        product.IsActive = dto.IsActive;

        await _db.SaveChangesAsync();

        var sales = await GetMonthlySalesAsync(new List<int> { id });
        return MapToDto(product, sales.GetValueOrDefault(id, 0), includeInternal: true);
    }

    public async Task<ProductDto?> UpdateInventoryAsync(int id, UpdateInventoryDto dto)
    {
        var product = await _db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        if (product == null) return null;

        product.StockQuantityStore = Math.Max(0, dto.StockQuantityStore);
        product.StockQuantityWarehouse = Math.Max(0, dto.StockQuantityWarehouse);
        product.LocationStore = string.IsNullOrWhiteSpace(dto.LocationStore) ? null : dto.LocationStore.Trim();
        product.LocationWarehouse = string.IsNullOrWhiteSpace(dto.LocationWarehouse) ? null : dto.LocationWarehouse.Trim();

        await _db.SaveChangesAsync();
        var sales = await GetMonthlySalesAsync(new List<int> { id });
        return MapToDto(product, sales.GetValueOrDefault(id, 0), includeInternal: true);
    }

    private static List<string> NormalizeImages(List<string>? images)
    {
        if (images == null || images.Count == 0) return new List<string>();
        return images
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Distinct()
            .ToList();
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return false;

        var usedInOrders = await _db.OrderItems.AnyAsync(i => i.ProductId == id);
        var usedInPackages = await _db.PackageItems.AnyAsync(i => i.ProductId == id);
        if (usedInOrders || usedInPackages)
            throw new InvalidOperationException("לא ניתן למחוק מוצר שמופיע בהזמנה או במארז. אפשר להשבית אותו.");

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        return true;
    }

    private static void ValidateProduct(decimal price, decimal costPrice, int store, int warehouse)
    {
        if (price < 0 || costPrice < 0)
            throw new ArgumentException("מחיר ומחיר עלות לא יכולים להיות שליליים.");
        if (store < 0 || warehouse < 0)
            throw new ArgumentException("מלאי לא יכול להיות שלילי.");
    }

    private static ProductDto MapToDto(Product p, int monthlySales, bool includeInternal)
    {
        var total = p.StockQuantityStore + p.StockQuantityWarehouse;
        var margin = p.Price > 0
            ? Math.Round((p.Price - p.CostPrice) / p.Price * 100m, 2)
            : 0m;
        return new ProductDto
        {
            Id = p.Id,
            NameHe = p.NameHe,
            NameEn = p.NameEn,
            DescriptionHe = p.DescriptionHe,
            DescriptionEn = p.DescriptionEn,
            Price = p.Price,
            CostPrice = includeInternal ? p.CostPrice : 0,
            Barcode = p.Barcode,
            ImageUrl = p.ImageUrl,
            Images = p.Images?.ToList() ?? new List<string>(),
            CategoryId = p.CategoryId,
            CategoryNameHe = p.Category.NameHe,
            CategoryNameEn = p.Category.NameEn,
            StockQuantityStore = includeInternal ? p.StockQuantityStore : 0,
            StockQuantityWarehouse = includeInternal ? p.StockQuantityWarehouse : 0,
            LocationStore = includeInternal ? p.LocationStore : null,
            LocationWarehouse = includeInternal ? p.LocationWarehouse : null,
            StockQuantity = total,
            ProfitMargin = includeInternal ? margin : 0,
            MonthlySalesCount = monthlySales,
            IsHot = monthlySales > HotThreshold,
            IsActive = p.IsActive
        };
    }
}
