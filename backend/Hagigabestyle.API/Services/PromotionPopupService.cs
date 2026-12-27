using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.DTOs;
using Hagigabestyle.API.Models;

namespace Hagigabestyle.API.Services;

public class PromotionPopupService
{
    private readonly AppDbContext _db;
    private readonly CouponService _couponService;
    private readonly EmailService _emailService;

    public PromotionPopupService(AppDbContext db, CouponService couponService, EmailService emailService)
    {
        _db = db;
        _couponService = couponService;
        _emailService = emailService;
    }

    public async Task<PromotionPopupDto> GetAsync()
    {
        var row = await EnsureSettingsAsync();
        return MapSettings(row);
    }

    public async Task<PromotionPopupDto> UpdateAsync(UpdatePromotionPopupDto dto)
    {
        var row = await EnsureSettingsAsync();
        row.IsEnabled = dto.IsEnabled;
        row.TitleHe = dto.TitleHe?.Trim() ?? string.Empty;
        row.TitleEn = dto.TitleEn?.Trim() ?? string.Empty;
        row.BodyHe = dto.BodyHe?.Trim() ?? string.Empty;
        row.BodyEn = dto.BodyEn?.Trim() ?? string.Empty;
        row.ImageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl) ? null : dto.ImageUrl.Trim();
        row.WhatsAppGroupUrl = string.IsNullOrWhiteSpace(dto.WhatsAppGroupUrl) ? null : dto.WhatsAppGroupUrl.Trim();
        row.ShowNewsletterSignup = dto.ShowNewsletterSignup;
        row.CouponDiscountPercent = Math.Clamp(dto.CouponDiscountPercent, 0, 100);
        row.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return MapSettings(row);
    }

    public async Task<NewsletterSubscriberDto> SubscribeAsync(NewsletterSubscribeDto dto)
    {
        var email = dto.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(email) || !new EmailAddressAttribute().IsValid(email))
            throw new ArgumentException("כתובת אימייל לא תקינה.");

        var name = dto.Name?.Trim() ?? string.Empty;
        var phone = dto.Phone?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("נא להזין שם.");
        if (string.IsNullOrEmpty(phone))
            throw new ArgumentException("נא להזין טלפון.");

        var settings = await EnsureSettingsAsync();
        NewsletterSubscriber subscriber;

        var existing = await _db.NewsletterSubscribers.FirstOrDefaultAsync(s => s.Email == email);
        var isNew = existing == null;
        if (existing != null)
        {
            subscriber = existing;
        }
        else
        {
            subscriber = new NewsletterSubscriber
            {
                Email = email,
                Name = name,
                Phone = phone,
                CreatedAt = DateTime.UtcNow,
            };
            _db.NewsletterSubscribers.Add(subscriber);
        }

        await _db.SaveChangesAsync();

        if (isNew)
        {
            var coupon = await _couponService.IssueNewsletterCouponAsync(subscriber, settings.CouponDiscountPercent);
            if (coupon != null)
            {
                var mailName = subscriber.Name ?? name;
                var mailEmail = subscriber.Email;
                var mailCode = coupon.Code;
                var mailPercent = coupon.DiscountPercent;
                _ = Task.Run(() => _emailService.SendPromotionCouponAsync(mailName, mailEmail, mailCode, mailPercent));
            }
        }

        return new NewsletterSubscriberDto
        {
            Email = subscriber.Email,
            CreatedAt = subscriber.CreatedAt,
        };
    }

    public async Task<List<NewsletterSubscriberDto>> ListSubscribersAsync()
    {
        var list = await _db.NewsletterSubscribers
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
        return list.Select(MapSubscriber).ToList();
    }

    private async Task<PromotionPopupSettings> EnsureSettingsAsync()
    {
        var row = await _db.PromotionPopupSettings.FirstOrDefaultAsync(s => s.Id == 1);
        if (row != null) return row;

        row = new PromotionPopupSettings
        {
            Id = 1,
            IsEnabled = false,
            TitleHe = "מבצע מיוחד!",
            TitleEn = "Special offer!",
            BodyHe = "הצטרפו לרשימת התפוצה או לקבוצת הוואטסאפ לעדכונים ומבצעים.",
            BodyEn = "Join our mailing list or WhatsApp group for deals and updates.",
            CouponDiscountPercent = 10,
            UpdatedAt = DateTime.UtcNow,
        };
        _db.PromotionPopupSettings.Add(row);
        await _db.SaveChangesAsync();
        return row;
    }

    private static PromotionPopupDto MapSettings(PromotionPopupSettings row) => new()
    {
        IsEnabled = row.IsEnabled,
        TitleHe = row.TitleHe,
        TitleEn = row.TitleEn,
        BodyHe = row.BodyHe,
        BodyEn = row.BodyEn,
        ImageUrl = row.ImageUrl,
        WhatsAppGroupUrl = row.WhatsAppGroupUrl,
        ShowNewsletterSignup = row.ShowNewsletterSignup,
        CouponDiscountPercent = row.CouponDiscountPercent,
        UpdatedAt = row.UpdatedAt,
    };

    private static NewsletterSubscriberDto MapSubscriber(NewsletterSubscriber s) => new()
    {
        Id = s.Id,
        Email = s.Email,
        Name = s.Name,
        Phone = s.Phone,
        CreatedAt = s.CreatedAt,
    };
}