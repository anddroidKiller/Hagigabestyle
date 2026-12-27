using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.Services;

public class OrderService
{
    private readonly AppDbContext _db;
    private readonly CouponService _couponService;
    private readonly PromotionDealService _promotionDeals;

    public OrderService(AppDbContext db, CouponService couponService, PromotionDealService promotionDeals)
    {
        _db = db;
        _couponService = couponService;
        _promotionDeals = promotionDeals;
    }

    public async Task<CreateOrderResultDto> CreateAsync(CreateOrderDto dto)
    {
        decimal subtotalAmount = 0;
        var orderItems = new List<OrderItem>();

        foreach (var item in dto.Items)
        {
            decimal unitPrice = 0;

            if (item.ProductId.HasValue)
            {
                var product = await _db.Products.FindAsync(item.ProductId.Value);
                if (product == null) throw new ArgumentException($"Product {item.ProductId} not found");
                unitPrice = product.Price;
            }
            else if (item.PackageId.HasValue)
            {
                var package = await _db.Packages.FindAsync(item.PackageId.Value);
                if (package == null) throw new ArgumentException($"Package {item.PackageId} not found");
                unitPrice = package.Price;
            }

            subtotalAmount += unitPrice * item.Quantity;
            orderItems.Add(new OrderItem
            {
                ProductId = item.ProductId,
                PackageId = item.PackageId,
                Quantity = item.Quantity,
                UnitPrice = unitPrice
            });
        }

        var promotionDiscount = await _promotionDeals.CalculateDiscountAsync(
            dto.Items.Where(i => i.ProductId.HasValue).Select(i => (i.ProductId!.Value, i.Quantity)));
        var afterPromotion = subtotalAmount - promotionDiscount;

        decimal discountAmount = 0;
        string? couponCode = null;
        PromotionCoupon? couponToMark = null;

        if (!string.IsNullOrWhiteSpace(dto.CouponCode))
        {
            var resolved = await _couponService.ResolveForOrderAsync(
                dto.CouponCode,
                afterPromotion,
                dto.CustomerEmail);
            discountAmount = resolved.DiscountAmount;
            couponCode = resolved.NormalizedCode;
            couponToMark = resolved.Coupon;
        }

        var merchandiseTotal = afterPromotion - discountAmount;

        var settings = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Id == 1);
        var minDelivery = settings?.MinDeliveryOrderAmount ?? 0;
        var deliveryFee = settings?.DeliveryFee ?? 0;
        var minPickup = settings?.MinPickupOrderAmount ?? 0;

        decimal shippingFee = 0;
        if (dto.ShippingMethod == ShippingMethod.Delivery)
        {
            if (minDelivery > 0 && merchandiseTotal < minDelivery)
                throw new ArgumentException($"סכום מינימלי להזמנה במשלוח: ₪{minDelivery:F2}");
            shippingFee = deliveryFee;
        }
        else if (minPickup > 0 && merchandiseTotal < minPickup)
        {
            throw new ArgumentException($"סכום מינימלי להזמנה באיסוף עצמי: ₪{minPickup:F2}");
        }

        var totalAmount = merchandiseTotal + shippingFee;

        var order = new Order
        {
            CustomerName = dto.CustomerName,
            CustomerPhone = dto.CustomerPhone,
            CustomerEmail = dto.CustomerEmail,
            ShippingAddress = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.ShippingAddress,
            City = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.City,
            ShippingMethod = dto.ShippingMethod,
            Notes = dto.Notes,
            SubtotalAmount = subtotalAmount,
            PromotionDiscountAmount = promotionDiscount,
            DiscountAmount = discountAmount,
            CouponCode = couponCode,
            ShippingFee = shippingFee,
            TotalAmount = totalAmount,
            Status = OrderStatus.Pending,
            OrderItems = orderItems
        };

        await using var tx = await _db.Database.BeginTransactionAsync();
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        if (couponToMark != null)
        {
            _couponService.MarkUsed(couponToMark, order.Id);
            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();

        return new CreateOrderResultDto
        {
            OrderId = order.Id,
            TotalAmount = totalAmount,
            PaymentUrl = null
        };
    }

    public async Task<List<OrderDto>> GetAllAsync()
    {
        return await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => MapToDto(o))
            .ToListAsync();
    }

    public async Task<OrderDto?> GetByIdAsync(int id)
    {
        return await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .Where(o => o.Id == id)
            .Select(o => MapToDto(o))
            .FirstOrDefaultAsync();
    }

    public async Task<OrderDto?> UpdateAsync(int id, UpdateOrderDto dto)
    {
        var order = await _db.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return null;

        // Rebuild items, repricing from current product/package prices
        decimal totalAmount = 0;
        var newItems = new List<OrderItem>();
        foreach (var item in dto.Items)
        {
            if (item.Quantity <= 0) continue;

            decimal unitPrice;
            if (item.ProductId.HasValue)
            {
                var product = await _db.Products.FindAsync(item.ProductId.Value)
                              ?? throw new ArgumentException($"Product {item.ProductId} not found");
                unitPrice = product.Price;
            }
            else if (item.PackageId.HasValue)
            {
                var package = await _db.Packages.FindAsync(item.PackageId.Value)
                              ?? throw new ArgumentException($"Package {item.PackageId} not found");
                unitPrice = package.Price;
            }
            else
            {
                continue;
            }

            totalAmount += unitPrice * item.Quantity;
            newItems.Add(new OrderItem
            {
                OrderId = order.Id,
                ProductId = item.ProductId,
                PackageId = item.PackageId,
                Quantity = item.Quantity,
                UnitPrice = unitPrice,
            });
        }

        var settings = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Id == 1);
        var deliveryFee = settings?.DeliveryFee ?? 0;
        var shippingFee = dto.ShippingMethod == ShippingMethod.Delivery ? deliveryFee : 0m;
        var promotionDiscount = await _promotionDeals.CalculateDiscountAsync(
            newItems.Where(i => i.ProductId.HasValue).Select(i => (i.ProductId!.Value, i.Quantity)));
        var merchandiseTotal = totalAmount - promotionDiscount - order.DiscountAmount;

        _db.OrderItems.RemoveRange(order.OrderItems);
        order.OrderItems = newItems;
        order.SubtotalAmount = totalAmount;
        order.PromotionDiscountAmount = promotionDiscount;
        order.ShippingFee = shippingFee;
        order.TotalAmount = merchandiseTotal + shippingFee;
        order.ShippingMethod = dto.ShippingMethod;
        order.ShippingAddress = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.ShippingAddress;
        order.City = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.City;
        order.Notes = dto.Notes;

        await _db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task<bool> UpdateStatusAsync(int id, OrderStatus status, string username, string fullName)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return false;

        if (order.Status == status)
        {
            // No change — nothing to record
            return true;
        }

        if (status == OrderStatus.Ready)
            throw new InvalidOperationException("ניתן להעביר הזמנה לסטטוס 'הזמנה מוכנה' רק בסיום תהליך הליקוט");

        ApplyStatusChange(order, status, username, fullName);
        await _db.SaveChangesAsync();
        return true;
    }

    /// <summary>Products to pick for an order, with packages expanded into their component products.</summary>
    public async Task<List<PickListItemDto>?> GetPickListAsync(int id)
    {
        var order = await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package!)
                .ThenInclude(p => p.PackageItems).ThenInclude(pi => pi.Product)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return null;

        var lines = new List<(Product Product, int Quantity)>();
        foreach (var oi in order.OrderItems)
        {
            if (oi.Product != null)
                lines.Add((oi.Product, oi.Quantity));
            else if (oi.Package != null)
                lines.AddRange(oi.Package.PackageItems.Select(pi => (pi.Product, pi.Quantity * oi.Quantity)));
        }

        return lines
            .GroupBy(l => l.Product.Id)
            .Select(g =>
            {
                var p = g.First().Product;
                return new PickListItemDto
                {
                    ProductId = p.Id,
                    NameHe = p.NameHe,
                    NameEn = p.NameEn,
                    Barcode = p.Barcode,
                    ImageUrl = p.ImageUrl,
                    LocationStore = p.LocationStore,
                    LocationWarehouse = p.LocationWarehouse,
                    Quantity = g.Sum(l => l.Quantity),
                };
            })
            .OrderBy(i => i.NameHe)
            .ToList();
    }

    /// <summary>Moves a Processing order to Ready once all items were picked. Returns false if the order doesn't exist.</summary>
    public async Task<bool> CompletePickingAsync(int id, string username, string fullName)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return false;

        if (order.Status != OrderStatus.Processing)
            throw new InvalidOperationException("ניתן לסיים ליקוט רק להזמנה בסטטוס 'בטיפול'");

        ApplyStatusChange(order, OrderStatus.Ready, username, fullName);
        await _db.SaveChangesAsync();
        return true;
    }

    private void ApplyStatusChange(Order order, OrderStatus status, string username, string fullName)
    {
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            OldStatus = order.Status,
            NewStatus = status,
            ChangedByUsername = username,
            ChangedByFullName = fullName,
            ChangedAt = DateTime.UtcNow,
        });
        order.Status = status;
    }

    /// <summary>Marks a pending order as paid after a verified gateway callback. Returns true if status changed to Paid (first time).</summary>
    public async Task<bool> RecordSuccessfulPaymentAsync(int id, string? gatewayTransactionId, string username, string fullName)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return false;

        if (!string.IsNullOrEmpty(gatewayTransactionId))
            order.TranzilaTransactionId = gatewayTransactionId;

        if (order.Status == OrderStatus.Paid)
        {
            await _db.SaveChangesAsync();
            return false;
        }

        var oldStatus = order.Status;
        order.Status = OrderStatus.Paid;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            OldStatus = oldStatus,
            NewStatus = OrderStatus.Paid,
            ChangedByUsername = username,
            ChangedByFullName = fullName,
            ChangedAt = DateTime.UtcNow,
        });

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<List<OrderStatusHistoryDto>> GetStatusHistoryAsync(int orderId)
    {
        return await _db.OrderStatusHistories
            .Where(h => h.OrderId == orderId)
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new OrderStatusHistoryDto
            {
                Id = h.Id,
                OrderId = h.OrderId,
                OldStatus = h.OldStatus.ToString(),
                NewStatus = h.NewStatus.ToString(),
                ChangedByUsername = h.ChangedByUsername,
                ChangedByFullName = h.ChangedByFullName,
                ChangedAt = h.ChangedAt,
            })
            .ToListAsync();
    }

    public async Task<DashboardDto> GetDashboardAsync()
    {
        var orders = _db.Orders.AsQueryable();

        return new DashboardDto
        {
            TotalOrders = await orders.CountAsync(),
            PendingOrders = await orders.CountAsync(o => o.Status == OrderStatus.Pending),
            TotalRevenue = await orders.Where(o => o.Status == OrderStatus.Paid || o.Status == OrderStatus.Delivered).SumAsync(o => o.TotalAmount),
            TotalProducts = await _db.Products.CountAsync(p => p.IsActive),
            TotalPackages = await _db.Packages.CountAsync(p => p.IsActive),
            RecentOrders = await orders
                .OrderByDescending(o => o.CreatedAt)
                .Take(10)
                .Select(o => new RecentOrderDto
                {
                    Id = o.Id,
                    CustomerName = o.CustomerName,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status.ToString(),
                    CreatedAt = o.CreatedAt
                })
                .ToListAsync()
        };
    }

    private static OrderDto MapToDto(Order o) => new()
    {
        Id = o.Id,
        CustomerName = o.CustomerName,
        CustomerPhone = o.CustomerPhone,
        CustomerEmail = o.CustomerEmail,
        ShippingAddress = o.ShippingAddress,
        City = o.City,
        ShippingMethod = o.ShippingMethod.ToString(),
        SubtotalAmount = o.SubtotalAmount,
        PromotionDiscountAmount = o.PromotionDiscountAmount,
        DiscountAmount = o.DiscountAmount,
        CouponCode = o.CouponCode,
        ShippingFee = o.ShippingFee,
        TotalAmount = o.TotalAmount,
        Status = o.Status.ToString(),
        PaymentReference = o.TranzilaTransactionId,
        Notes = o.Notes,
        CreatedAt = o.CreatedAt,
        Items = o.OrderItems.Select(oi => new OrderItemDto
        {
            ProductId = oi.ProductId,
            PackageId = oi.PackageId,
            Barcode = oi.Product?.Barcode,
            NameHe = oi.Product?.NameHe ?? oi.Package?.NameHe ?? "",
            NameEn = oi.Product?.NameEn ?? oi.Package?.NameEn ?? "",
            Quantity = oi.Quantity,
            UnitPrice = oi.UnitPrice
        }).ToList()
    };
}
