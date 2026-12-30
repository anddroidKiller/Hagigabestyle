using System.Net.Mail;
using System.Security.Cryptography;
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
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        AppDbContext db,
        CouponService couponService,
        PromotionDealService promotionDeals,
        ILogger<OrderService> logger)
    {
        _db = db;
        _couponService = couponService;
        _promotionDeals = promotionDeals;
        _logger = logger;
    }

    public async Task<CreateOrderResultDto> CreateAsync(CreateOrderDto dto)
    {
        ValidateCustomer(dto);

        decimal subtotalAmount = 0;
        var orderItems = new List<OrderItem>();
        var requiredStock = new Dictionary<int, int>();

        await using var tx = await _db.Database.BeginTransactionAsync();

        foreach (var item in dto.Items)
        {
            if (item.Quantity <= 0 || item.Quantity > 999)
                throw new ArgumentException("כמות הפריט אינה תקינה.");

            decimal unitPrice;
            if (item.ProductId.HasValue)
            {
                var product = await LockProductAsync(item.ProductId.Value);
                if (product == null || !product.IsActive)
                    throw new ArgumentException("אחד המוצרים אינו זמין.");
                unitPrice = product.Price;
                AddRequired(requiredStock, product.Id, item.Quantity);
            }
            else if (item.PackageId.HasValue)
            {
                var package = await _db.Packages
                    .Include(p => p.PackageItems)
                    .FirstOrDefaultAsync(p => p.Id == item.PackageId.Value);
                if (package == null || !package.IsActive)
                    throw new ArgumentException("אחד המארזים אינו זמין.");
                unitPrice = package.Price;
                foreach (var packageItem in package.PackageItems)
                {
                    if (packageItem.Quantity <= 0)
                        throw new ArgumentException("אחד המארזים אינו זמין.");
                    var product = await LockProductAsync(packageItem.ProductId);
                    if (product == null || !product.IsActive)
                        throw new ArgumentException("אחד המוצרים במארז אינו זמין.");
                    AddRequired(requiredStock, product.Id, packageItem.Quantity * item.Quantity);
                }
            }
            else
            {
                throw new ArgumentException("פריט בהזמנה אינו תקין.");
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

        await ReserveStockAsync(requiredStock);

        var promotionDiscount = await _promotionDeals.CalculateDiscountAsync(
            dto.Items.Where(i => i.ProductId.HasValue).Select(i => (i.ProductId!.Value, i.Quantity)));
        var afterPromotion = subtotalAmount - promotionDiscount;

        decimal discountAmount = 0;
        string? couponCode = null;

        if (!string.IsNullOrWhiteSpace(dto.CouponCode))
        {
            var resolved = await _couponService.ResolveForOrderAsync(
                dto.CouponCode,
                afterPromotion,
                dto.CustomerEmail);
            discountAmount = resolved.DiscountAmount;
            couponCode = resolved.NormalizedCode;
        }

        var merchandiseTotal = afterPromotion - discountAmount;
        if (merchandiseTotal < 0)
            throw new ArgumentException("סכום ההזמנה אינו תקין.");

        var settings = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Id == 1);
        var minDelivery = settings?.MinDeliveryOrderAmount ?? 0;
        var minPickup = settings?.MinPickupOrderAmount ?? 0;

        decimal shippingFee = 0;
        if (dto.ShippingMethod == ShippingMethod.Delivery)
        {
            if (minDelivery > 0 && merchandiseTotal < minDelivery)
                throw new ArgumentException($"סכום מינימלי להזמנה במשלוח: ₪{minDelivery:F2}");
            shippingFee = ResolveDeliveryFee(settings, merchandiseTotal);
        }
        else if (minPickup > 0 && merchandiseTotal < minPickup)
        {
            throw new ArgumentException($"סכום מינימלי להזמנה באיסוף עצמי: ₪{minPickup:F2}");
        }

        var order = new Order
        {
            CustomerName = dto.CustomerName.Trim(),
            CustomerPhone = dto.CustomerPhone.Trim(),
            CustomerEmail = string.IsNullOrWhiteSpace(dto.CustomerEmail) ? null : dto.CustomerEmail.Trim(),
            ShippingAddress = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.ShippingAddress?.Trim(),
            City = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.City?.Trim(),
            ShippingMethod = dto.ShippingMethod,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            SubtotalAmount = subtotalAmount,
            PromotionDiscountAmount = promotionDiscount,
            DiscountAmount = discountAmount,
            CouponCode = couponCode,
            ShippingFee = shippingFee,
            TotalAmount = merchandiseTotal + shippingFee,
            Status = OrderStatus.Pending,
            PublicToken = CreatePublicToken(),
            StockReserved = true,
            AcceptedCancellationPolicy = true,
            OrderItems = orderItems
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return new CreateOrderResultDto
        {
            OrderId = order.Id,
            PublicToken = order.PublicToken,
            TotalAmount = order.TotalAmount,
            PaymentUrl = null
        };
    }

    public async Task<List<OrderDto>> GetAllAsync()
    {
        return await AdminVisibleOrders()
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => MapToDto(o))
            .ToListAsync();
    }

    public async Task<OrderDto?> GetAdminByIdAsync(int id)
    {
        return await AdminVisibleOrders()
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .Where(o => o.Id == id)
            .Select(o => MapToDto(o))
            .FirstOrDefaultAsync();
    }

    public async Task<bool> IsAdminVisibleAsync(int id) =>
        await AdminVisibleOrders().AnyAsync(o => o.Id == id);

    public async Task<OrderDto?> GetByIdAsync(int id)
    {
        return await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .Where(o => o.Id == id)
            .Select(o => MapToDto(o))
            .FirstOrDefaultAsync();
    }

    public async Task<OrderDto?> GetPublicByIdAsync(int id, string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        var order = await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null || !TokenMatches(order.PublicToken, token))
            return null;

        return MapToDto(order);
    }

    public async Task<string?> GetPublicTokenAsync(int id) =>
        await _db.Orders.Where(o => o.Id == id).Select(o => o.PublicToken).FirstOrDefaultAsync();

    public async Task<OrderDto?> UpdateAsync(int id, UpdateOrderDto dto)
    {
        var order = await _db.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return null;

        if (order.Status != OrderStatus.Pending)
        {
            order.ShippingAddress = order.ShippingMethod == ShippingMethod.Pickup ? null : dto.ShippingAddress;
            order.City = order.ShippingMethod == ShippingMethod.Pickup ? null : dto.City;
            order.Notes = dto.Notes;
            await _db.SaveChangesAsync();
            return await GetByIdAsync(id);
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        if (order.StockReserved)
            await RestoreStockAsync(order);

        decimal totalAmount = 0;
        var newItems = new List<OrderItem>();
        var requiredStock = new Dictionary<int, int>();
        foreach (var item in dto.Items)
        {
            if (item.Quantity <= 0) continue;

            decimal unitPrice;
            if (item.ProductId.HasValue)
            {
                var product = await LockProductAsync(item.ProductId.Value)
                              ?? throw new ArgumentException($"Product {item.ProductId} not found");
                unitPrice = product.Price;
                AddRequired(requiredStock, product.Id, item.Quantity);
            }
            else if (item.PackageId.HasValue)
            {
                var package = await _db.Packages.Include(p => p.PackageItems)
                                  .FirstOrDefaultAsync(p => p.Id == item.PackageId.Value)
                              ?? throw new ArgumentException($"Package {item.PackageId} not found");
                unitPrice = package.Price;
                foreach (var packageItem in package.PackageItems)
                    AddRequired(requiredStock, packageItem.ProductId, packageItem.Quantity * item.Quantity);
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

        if (newItems.Count == 0)
            throw new ArgumentException("ההזמנה חייבת לכלול לפחות פריט אחד.");

        await ReserveStockAsync(requiredStock);

        var settings = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Id == 1);
        var promotionDiscount = await _promotionDeals.CalculateDiscountAsync(
            newItems.Where(i => i.ProductId.HasValue).Select(i => (i.ProductId!.Value, i.Quantity)));

        var couponDiscount = order.DiscountAmount;
        if (!string.IsNullOrWhiteSpace(order.CouponCode))
        {
            var coupon = await _db.PromotionCoupons.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Code == order.CouponCode);
            couponDiscount = coupon == null
                ? 0
                : CouponService.CalcDiscount(totalAmount - promotionDiscount, coupon.DiscountPercent);
        }

        var merchandiseTotal = totalAmount - promotionDiscount - couponDiscount;
        if (merchandiseTotal < 0) merchandiseTotal = 0;
        var shippingFee = dto.ShippingMethod == ShippingMethod.Delivery
            ? ResolveDeliveryFee(settings, merchandiseTotal)
            : 0m;

        _db.OrderItems.RemoveRange(order.OrderItems);
        order.OrderItems = newItems;
        order.SubtotalAmount = totalAmount;
        order.PromotionDiscountAmount = promotionDiscount;
        order.DiscountAmount = couponDiscount;
        order.ShippingFee = shippingFee;
        order.TotalAmount = merchandiseTotal + shippingFee;
        order.ShippingMethod = dto.ShippingMethod;
        order.ShippingAddress = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.ShippingAddress;
        order.City = dto.ShippingMethod == ShippingMethod.Pickup ? null : dto.City;
        order.Notes = dto.Notes;
        order.StockReserved = true;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return await GetByIdAsync(id);
    }

    public async Task<bool> UpdateStatusAsync(int id, OrderStatus status, string username, string fullName)
    {
        var order = await _db.Orders.Include(o => o.OrderItems).FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return false;

        if (order.Status == status)
            return true;

        if (status == OrderStatus.Paid)
            throw new InvalidOperationException("סטטוס שולם נקבע רק אחרי אישור תשלום");

        if (status == OrderStatus.Ready)
            throw new InvalidOperationException("ניתן להעביר הזמנה לסטטוס 'הזמנה מוכנה' רק בסיום תהליך הליקוט");

        if (order.Status == OrderStatus.Pending && status != OrderStatus.Cancelled)
            throw new InvalidOperationException("הזמנה ממתינה יכולה לעבור רק לביטול, או לשולם אחרי תשלום");

        if (status == OrderStatus.Cancelled && order.StockReserved)
        {
            await RestoreStockAsync(order);
            order.StockReserved = false;
        }

        ApplyStatusChange(order, status, username, fullName);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<List<PickListItemDto>?> GetPickListAsync(int id)
    {
        var order = await _db.Orders
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
            .Include(o => o.OrderItems).ThenInclude(oi => oi.Package!)
                .ThenInclude(p => p.PackageItems).ThenInclude(pi => pi.Product)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return null;

        var picked = await _db.OrderPickProgress
            .AsNoTracking()
            .Where(p => p.OrderId == id)
            .ToDictionaryAsync(p => p.ProductId, p => p.PickedQuantity);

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
                var quantity = g.Sum(l => l.Quantity);
                return new PickListItemDto
                {
                    ProductId = p.Id,
                    NameHe = p.NameHe,
                    NameEn = p.NameEn,
                    Barcode = p.Barcode,
                    ImageUrl = p.ImageUrl,
                    LocationStore = p.LocationStore,
                    LocationWarehouse = p.LocationWarehouse,
                    Quantity = quantity,
                    PickedQuantity = Math.Min(quantity, picked.GetValueOrDefault(p.Id)),
                };
            })
            .OrderBy(i => i.NameHe)
            .ToList();
    }

    public async Task<bool> SavePickProgressAsync(int orderId, int productId, int pickedQuantity)
    {
        var order = await _db.Orders.FindAsync(orderId);
        if (order == null) return false;
        if (order.Status != OrderStatus.Processing)
            throw new InvalidOperationException("ניתן לעדכן ליקוט רק להזמנה בסטטוס 'בטיפול'");

        var list = await GetPickListAsync(orderId);
        var line = list?.FirstOrDefault(i => i.ProductId == productId);
        if (line == null)
            throw new ArgumentException("המוצר אינו חלק מההזמנה.");

        var quantity = Math.Clamp(pickedQuantity, 0, line.Quantity);
        var row = await _db.OrderPickProgress.FindAsync(orderId, productId);
        if (row == null)
        {
            _db.OrderPickProgress.Add(new OrderPickProgress
            {
                OrderId = orderId,
                ProductId = productId,
                PickedQuantity = quantity,
            });
        }
        else
        {
            row.PickedQuantity = quantity;
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> CompletePickingAsync(int id, string username, string fullName)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return false;

        if (order.Status != OrderStatus.Processing)
            throw new InvalidOperationException("ניתן לסיים ליקוט רק להזמנה בסטטוס 'בטיפול'");

        var list = await GetPickListAsync(id) ?? [];
        if (list.Count == 0 || list.Any(i => i.PickedQuantity < i.Quantity))
            throw new InvalidOperationException("יש ללקט את כל הפריטים לפני סיום");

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

    public async Task<bool> RecordSuccessfulPaymentAsync(
        int id,
        string? gatewayTransactionId,
        string username,
        string fullName,
        decimal? paidAmount)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return false;

        if (order.Status == OrderStatus.Paid)
        {
            if (!string.IsNullOrEmpty(gatewayTransactionId))
            {
                order.TranzilaTransactionId = gatewayTransactionId;
                await _db.SaveChangesAsync();
            }
            return false;
        }

        if (order.Status != OrderStatus.Pending)
        {
            _logger.LogWarning("Ignored payment for order {OrderId} in status {Status}", id, order.Status);
            return false;
        }

        if (paidAmount.HasValue && Math.Abs(paidAmount.Value - order.TotalAmount) > 0.05m)
        {
            _logger.LogWarning(
                "Payment amount mismatch for order {OrderId}. Expected {Expected}, got {Actual}",
                id, order.TotalAmount, paidAmount.Value);
            return false;
        }

        if (!string.IsNullOrEmpty(gatewayTransactionId))
            order.TranzilaTransactionId = gatewayTransactionId;

        if (!string.IsNullOrWhiteSpace(order.CouponCode))
        {
            var marked = await _couponService.TryMarkUsedAsync(order.CouponCode, order.Id);
            if (!marked)
                _logger.LogWarning("Coupon {Code} could not be marked used for paid order {OrderId}", order.CouponCode, order.Id);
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
        var paidStatuses = new[]
        {
            OrderStatus.Paid,
            OrderStatus.Processing,
            OrderStatus.Ready,
            OrderStatus.Shipped,
            OrderStatus.Delivered,
        };

        var visibleOrders = AdminVisibleOrders();

        return new DashboardDto
        {
            TotalOrders = await visibleOrders.CountAsync(),
            PendingOrders = 0,
            TotalRevenue = await orders.Where(o => paidStatuses.Contains(o.Status)).SumAsync(o => o.TotalAmount),
            TotalProducts = await _db.Products.CountAsync(p => p.IsActive),
            TotalPackages = await _db.Packages.CountAsync(p => p.IsActive),
            RecentOrders = await visibleOrders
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

    public async Task<int> DeleteExpiredPendingOrdersAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - maxAge;
        var expiredIds = await _db.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt <= cutoff)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var id in expiredIds)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"Orders\" WHERE \"Id\" = {id} FOR UPDATE",
                cancellationToken);

            var order = await _db.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

            if (order == null || order.Status != OrderStatus.Pending || order.CreatedAt > cutoff)
            {
                await tx.RollbackAsync(cancellationToken);
                continue;
            }

            if (order.StockReserved)
            {
                await RestoreStockAsync(order);
                order.StockReserved = false;
            }

            _db.Orders.Remove(order);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            deleted++;
            _logger.LogInformation("Deleted unpaid pending order {OrderId} after {Minutes} minute(s)", id, maxAge.TotalMinutes);
        }

        return deleted;
    }

    private IQueryable<Order> AdminVisibleOrders() =>
        _db.Orders.Where(o =>
            o.Status != OrderStatus.Pending &&
            (o.Status != OrderStatus.Cancelled
             || o.TranzilaTransactionId != null
             || _db.OrderStatusHistories.Any(h => h.OrderId == o.Id && h.NewStatus == OrderStatus.Paid)));

    private static decimal ResolveDeliveryFee(SiteSettings? settings, decimal merchandiseTotal)
    {
        var freeShippingMin = settings?.FreeShippingMinAmount ?? SiteSettingsService.MinFreeShippingAmount;
        if (freeShippingMin < SiteSettingsService.MinFreeShippingAmount)
            freeShippingMin = SiteSettingsService.MinFreeShippingAmount;
        if (merchandiseTotal >= freeShippingMin)
            return 0m;
        return settings?.DeliveryFee ?? 0m;
    }

    private static void ValidateCustomer(CreateOrderDto dto)
    {
        if (dto.Items == null || dto.Items.Count == 0)
            throw new ArgumentException("ההזמנה חייבת לכלול לפחות פריט אחד.");
        if (dto.Items.Count > 100)
            throw new ArgumentException("ההזמנה כוללת יותר מדי פריטים.");

        var name = dto.CustomerName?.Trim() ?? "";
        if (name.Length is < 2 or > 200)
            throw new ArgumentException("נא להזין שם מלא.");

        var phone = dto.CustomerPhone?.Trim() ?? "";
        if (phone.Length is < 9 or > 20)
            throw new ArgumentException("נא להזין מספר טלפון תקין.");

        var email = dto.CustomerEmail?.Trim() ?? "";
        if (email.Length == 0 || email.Length > 320 || !IsEmail(email))
            throw new ArgumentException("נא להזין אימייל תקין.");

        if (dto.ShippingMethod == ShippingMethod.Delivery)
        {
            if (string.IsNullOrWhiteSpace(dto.ShippingAddress) || dto.ShippingAddress.Trim().Length > 300)
                throw new ArgumentException("נא להזין כתובת למשלוח.");
            if (string.IsNullOrWhiteSpace(dto.City) || dto.City.Trim().Length > 100)
                throw new ArgumentException("נא להזין עיר.");
        }

        if (!string.IsNullOrWhiteSpace(dto.Notes) && dto.Notes.Trim().Length > 1000)
            throw new ArgumentException("ההערות ארוכות מדי.");

        if (!dto.AcceptCancellationPolicy)
            throw new ArgumentException("יש לאשר את מדיניות הביטול.");
    }

    private static bool IsEmail(string email)
    {
        try
        {
            var parsed = new MailAddress(email);
            return parsed.Address == email;
        }
        catch
        {
            return false;
        }
    }

    private async Task<Product?> LockProductAsync(int id)
    {
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Products\" WHERE \"Id\" = {id} FOR UPDATE");
        return await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
    }

    private async Task ReserveStockAsync(Dictionary<int, int> required)
    {
        foreach (var (productId, quantity) in required)
        {
            var product = await LockProductAsync(productId)
                          ?? throw new ArgumentException("אחד המוצרים אינו זמין.");
            var available = product.StockQuantityStore + product.StockQuantityWarehouse;
            if (available < quantity)
                throw new ArgumentException($"אין מספיק מלאי עבור {product.NameHe}.");

            var fromStore = Math.Min(product.StockQuantityStore, quantity);
            product.StockQuantityStore -= fromStore;
            product.StockQuantityWarehouse -= quantity - fromStore;
        }
    }

    private async Task RestoreStockAsync(Order order)
    {
        var required = new Dictionary<int, int>();
        foreach (var item in order.OrderItems)
        {
            if (item.ProductId.HasValue)
            {
                AddRequired(required, item.ProductId.Value, item.Quantity);
            }
            else if (item.PackageId.HasValue)
            {
                var packageItems = await _db.PackageItems
                    .Where(pi => pi.PackageId == item.PackageId.Value)
                    .ToListAsync();
                foreach (var packageItem in packageItems)
                    AddRequired(required, packageItem.ProductId, packageItem.Quantity * item.Quantity);
            }
        }

        foreach (var (productId, quantity) in required)
        {
            var product = await LockProductAsync(productId);
            if (product == null) continue;
            product.StockQuantityWarehouse += quantity;
        }
    }

    private static void AddRequired(Dictionary<int, int> required, int productId, int quantity)
    {
        required[productId] = required.GetValueOrDefault(productId) + quantity;
    }

    private static string CreatePublicToken()
    {
        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool TokenMatches(string stored, string provided)
    {
        var left = System.Text.Encoding.UTF8.GetBytes(stored);
        var right = System.Text.Encoding.UTF8.GetBytes(provided.Trim());
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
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
