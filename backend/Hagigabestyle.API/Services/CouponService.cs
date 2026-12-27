using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.Services;

public class CouponService
{
    private readonly AppDbContext _db;

    public CouponService(AppDbContext db) => _db = db;

    public static decimal CalcDiscount(decimal subtotal, int discountPercent)
    {
        if (discountPercent <= 0 || subtotal <= 0) return 0;
        var discount = Math.Round(subtotal * discountPercent / 100m, 2, MidpointRounding.AwayFromZero);
        return Math.Min(discount, subtotal);
    }

    public async Task<ValidateCouponResultDto> ValidateAsync(ValidateCouponDto dto)
    {
        var code = dto.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(code))
        {
            return Invalid("נא להזין קוד קופון.");
        }

        if (dto.Subtotal <= 0)
        {
            return Invalid("סכום ההזמנה אינו תקין.");
        }

        var coupon = await _db.PromotionCoupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code);
        var customerEmail = dto.CustomerEmail?.Trim().ToLowerInvariant();
        if (coupon == null
            || coupon.UsedAt != null
            || string.IsNullOrEmpty(customerEmail)
            || !string.Equals(coupon.Email, customerEmail, StringComparison.OrdinalIgnoreCase))
        {
            return Invalid("קוד הקופון אינו תקף.");
        }

        var discount = CalcDiscount(dto.Subtotal, coupon.DiscountPercent);
        return new ValidateCouponResultDto
        {
            Valid = true,
            Message = $"הנחה של {coupon.DiscountPercent}% הוחלה.",
            DiscountPercent = coupon.DiscountPercent,
            DiscountAmount = discount,
            TotalAfterDiscount = dto.Subtotal - discount,
        };
    }

    public async Task<(PromotionCoupon Coupon, decimal DiscountAmount, string NormalizedCode)> ResolveForOrderAsync(
        string couponCode,
        decimal subtotal,
        string? customerEmail)
    {
        var validation = await ValidateAsync(new ValidateCouponDto
        {
            Code = couponCode,
            Subtotal = subtotal,
            CustomerEmail = customerEmail,
        });
        if (!validation.Valid)
            throw new ArgumentException(validation.Message ?? "קופון לא תקף.");

        var code = couponCode.Trim().ToUpperInvariant();
        var coupon = await _db.PromotionCoupons.FirstOrDefaultAsync(c => c.Code == code);
        if (coupon == null || coupon.UsedAt != null)
            throw new ArgumentException("קוד הקופון אינו תקף.");

        return (coupon, validation.DiscountAmount, code);
    }

    public async Task<bool> TryMarkUsedAsync(string couponCode, int orderId)
    {
        var code = couponCode.Trim().ToUpperInvariant();
        var updated = await _db.PromotionCoupons
            .Where(c => c.Code == code && c.UsedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.UsedAt, DateTime.UtcNow)
                .SetProperty(c => c.OrderId, orderId));
        return updated == 1;
    }

    public async Task<PromotionCoupon?> IssueNewsletterCouponAsync(
        NewsletterSubscriber subscriber,
        int discountPercent)
    {
        if (discountPercent <= 0)
            return null;

        var existingUnused = await _db.PromotionCoupons
            .Where(c => c.NewsletterSubscriberId == subscriber.Id && c.UsedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync();
        if (existingUnused != null)
            return existingUnused;

        for (var attempt = 0; attempt < 8; attempt++)
        {
            var code = GenerateCode();
            if (await _db.PromotionCoupons.AnyAsync(c => c.Code == code))
                continue;

            var coupon = new PromotionCoupon
            {
                Code = code,
                Email = subscriber.Email,
                DiscountPercent = discountPercent,
                NewsletterSubscriberId = subscriber.Id,
                CreatedAt = DateTime.UtcNow,
            };
            _db.PromotionCoupons.Add(coupon);
            await _db.SaveChangesAsync();
            return coupon;
        }

        throw new InvalidOperationException("לא ניתן לייצר קוד קופון ייחודי.");
    }

    public async Task<List<PromotionCouponDto>> ListCouponsAsync()
    {
        return await _db.PromotionCoupons
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new PromotionCouponDto
            {
                Id = c.Id,
                Code = c.Code,
                Email = c.Email,
                DiscountPercent = c.DiscountPercent,
                CreatedAt = c.CreatedAt,
                UsedAt = c.UsedAt,
                OrderId = c.OrderId,
            })
            .ToListAsync();
    }

    private static string GenerateCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        var suffix = new char[8];
        for (var i = 0; i < suffix.Length; i++)
            suffix[i] = chars[bytes[i] % chars.Length];
        return "HBS-" + new string(suffix);
    }

    private static ValidateCouponResultDto Invalid(string message) => new()
    {
        Valid = false,
        Message = message,
    };
}