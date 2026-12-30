using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Hagigabestyle.API.Data;

namespace Hagigabestyle.API.Services;

public class SeoService
{
    public const string DefaultBaseUrl = "https://www.hagigabestyle.co.il";

    private static readonly JsonSerializerOptions JsonLdOptions = new()
    {
        Encoder = JavaScriptEncoder.Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly Regex TitleRegex = new("<title>.*?</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex DescriptionRegex = new(
        "<meta\\s+name=[\"']description[\"']\\s+content=[\"'].*?[\"']\\s*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex RootRegex = new(
        "<div id=[\"']root[\"']>\\s*</div>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ExistingSeoTagsRegex = new(
        "<meta\\s+(?:name|property)=[\"'](?:robots|og:[^\"']+|twitter:[^\"']+)[\"'][^>]*>|<link\\s+rel=[\"']canonical[\"'][^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;
    private readonly SiteSettingsService _siteSettings;

    public SeoService(AppDbContext db, IWebHostEnvironment env, IConfiguration config, SiteSettingsService siteSettings)
    {
        _db = db;
        _env = env;
        _config = config;
        _siteSettings = siteSettings;
    }

    public static bool IsPreviewHtmlPath(string? rawPath)
    {
        var path = (rawPath ?? string.Empty).Trim();
        return path.Equals("/category-options.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/category-options-missing.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/category-options-plates-cups.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/category-options-cleaning.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/badge-options.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/frame-examples.html", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/north-cars.html", StringComparison.OrdinalIgnoreCase);
    }

    public string GetBaseUrl()
    {
        var configured = _config["Seo:BaseUrl"]?.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        var website = _config["Business:Website"]?.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(website))
            return website.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? website : $"https://{website}";

        return DefaultBaseUrl;
    }

    public string BuildRobotsTxt()
    {
        var baseUrl = GetBaseUrl();
        return
            $"""
            User-agent: *
            Allow: /
            Disallow: /admin
            Disallow: /cart
            Disallow: /checkout
            Disallow: /order-confirmation
            Disallow: /search
            Disallow: /api/
            Disallow: /category-options.html
            Disallow: /category-options-missing.html
            Disallow: /category-options-plates-cups.html
            Disallow: /category-options-cleaning.html
            Disallow: /badge-options.html
            Disallow: /frame-examples.html
            Disallow: /north-cars.html

            Sitemap: {baseUrl}/sitemap.xml

            """;
    }

    public async Task<string> BuildSitemapXmlAsync()
    {
        var baseUrl = GetBaseUrl();
        var urls = new List<(string Loc, string ChangeFreq, string Priority)>
        {
            ($"{baseUrl}/", "daily", "1.0"),
            ($"{baseUrl}/categories", "weekly", "0.9"),
            ($"{baseUrl}/packages", "weekly", "0.8"),
            ($"{baseUrl}/about", "monthly", "0.7"),
            ($"{baseUrl}/cancellation-policy", "yearly", "0.3"),
        };

        var categories = await _db.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder)
            .Select(c => c.Id)
            .ToListAsync();
        foreach (var id in categories)
            urls.Add(($"{baseUrl}/category/{id}", "weekly", "0.8"));

        var products = await _db.Products
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .ToListAsync();
        foreach (var id in products)
            urls.Add(($"{baseUrl}/product/{id}", "weekly", "0.7"));

        var packages = await _db.Packages
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .ToListAsync();
        foreach (var id in packages)
            urls.Add(($"{baseUrl}/package/{id}", "weekly", "0.7"));

        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");
        foreach (var (loc, changeFreq, priority) in urls)
        {
            sb.AppendLine("  <url>");
            sb.AppendLine($"    <loc>{WebUtility.HtmlEncode(loc)}</loc>");
            sb.AppendLine($"    <changefreq>{changeFreq}</changefreq>");
            sb.AppendLine($"    <priority>{priority}</priority>");
            sb.AppendLine("  </url>");
        }
        sb.AppendLine("</urlset>");
        return sb.ToString();
    }

    public async Task WriteSpaHtmlAsync(HttpContext context)
    {
        var indexPath = Path.Combine(_env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot"), "index.html");
        if (!File.Exists(indexPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync("Not found");
            return;
        }

        var html = await File.ReadAllTextAsync(indexPath);
        var nonce = context.Items["CspNonce"] as string;
        if (!string.IsNullOrWhiteSpace(nonce))
            html = html.Replace("GTM_NONCE", nonce, StringComparison.Ordinal);
        var page = await ResolvePageAsync(context.Request.Path.Value ?? "/");
        var settings = await _siteSettings.GetAsync();
        if (settings.IsMaintenanceMode)
            page.NoIndex = true;
        html = InjectSeo(html, page, nonce);

        context.Response.StatusCode = page.StatusCode;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache";
        if (page.NoIndex)
            context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

        await context.Response.WriteAsync(html);
    }

    private async Task<SeoPage> ResolvePageAsync(string rawPath)
    {
        var path = NormalizePath(rawPath);
        var baseUrl = GetBaseUrl();

        if (path is "/" or "")
        {
            return HomePage(baseUrl);
        }

        if (path == "/categories")
        {
            return new SeoPage
            {
                Title = "קטגוריות מוצרים לאירועים | חגיגה בסטייל",
                Description = "כל הקטגוריות של חגיגה בסטייל: צלחות, כוסות, סכו״ם, מפות, בלונים, תשמישי קדושה, תבניות ועוד כלים חד פעמיים לאירועים.",
                CanonicalPath = "/categories",
                Heading = "קטגוריות מוצרים לאירועים",
                BodyText = "בחרו קטגוריה ומצאו כלים חד פעמיים, תשמישי קדושה, אביזרים ומארזים לאירוע.",
                JsonLd = BreadcrumbJson(baseUrl, ("דף הבית", "/"), ("קטגוריות", "/categories")),
            };
        }

        if (path == "/packages")
        {
            return new SeoPage
            {
                Title = "מארזים לאירועים | חגיגה בסטייל",
                Description = "מארזים מוכנים לאירועים מחגיגה בסטייל: כלים חד פעמיים, תשמישי קדושה ואביזרים במחיר משתלם, עם איסוף עצמי או משלוח.",
                CanonicalPath = "/packages",
                Heading = "מארזים לאירועים",
                BodyText = "מארזים מוכנים עם כלים, תשמישי קדושה ואביזרים לאירוע, במחיר משתלם.",
                JsonLd = BreadcrumbJson(baseUrl, ("דף הבית", "/"), ("מארזים", "/packages")),
            };
        }

        if (path == "/about")
        {
            return new SeoPage
            {
                Title = "אודות החנות | חגיגה בסטייל נהריה",
                Description = "חגיגה בסטייל היא חנות לכלים חד פעמיים, תשמישי קדושה ואביזרים לאירועים בשלום הגליל 8, נהריה. איסוף עצמי, משלוחים ושירות אישי.",
                CanonicalPath = "/about",
                Heading = "אודות חגיגה בסטייל",
                BodyText = "חנות לכלים חד פעמיים, תשמישי קדושה ואביזרים לאירועים בנהריה, שלום הגליל 8.",
                JsonLd = LocalBusinessJson(baseUrl),
            };
        }

        if (path == "/cancellation-policy")
        {
            return new SeoPage
            {
                Title = "תקנון ביטול עסקה | חגיגה בסטייל",
                Description = "תקנון ביטול עסקה של חגיגה בסטייל בהתאם לתקנות הגנת הצרכן (ביטול עסקה), התשע\"א-2010 וחוק הגנת הצרכן, התשמ\"א-1981.",
                CanonicalPath = "/cancellation-policy",
                Heading = "תקנון ביטול עסקה",
                BodyText = "ביטול עסקה בהתאם לתקנות הגנת הצרכן (ביטול עסקה), התשע\"א-2010 וחוק הגנת הצרכן, התשמ\"א-1981.",
                JsonLd = BreadcrumbJson(baseUrl, ("דף הבית", "/"), ("תקנון ביטול עסקה", "/cancellation-policy")),
            };
        }

        if (path.StartsWith("/category/", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(path["/category/".Length..], out var categoryId))
        {
            return await CategoryPageAsync(baseUrl, categoryId);
        }

        if (path.StartsWith("/product/", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(path["/product/".Length..], out var productId))
        {
            return await ProductPageAsync(baseUrl, productId);
        }

        if (path.StartsWith("/package/", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(path["/package/".Length..], out var packageId))
        {
            return await PackagePageAsync(baseUrl, packageId);
        }

        if (IsPrivatePath(path))
        {
            return new SeoPage
            {
                Title = "חגיגה בסטייל",
                Description = "חגיגה בסטייל - מוצרים חד פעמיים, תשמישי קדושה ומארזים לאירועים",
                CanonicalPath = path,
                NoIndex = true,
                Heading = "חגיגה בסטייל",
                BodyText = "עמוד פנימי.",
            };
        }

        return new SeoPage
        {
            Title = "העמוד לא נמצא | חגיגה בסטייל",
            Description = "העמוד המבוקש לא נמצא באתר חגיגה בסטייל.",
            CanonicalPath = path,
            NoIndex = true,
            StatusCode = StatusCodes.Status404NotFound,
            Heading = "העמוד לא נמצא",
            BodyText = "חזרו לדף הבית של חגיגה בסטייל.",
        };
    }

    private SeoPage HomePage(string baseUrl) => new()
    {
        Title = "הפרטים הקטנים של החגיגה הגדולה | חגיגה בסטייל",
        Description = "חנות חגיגה בסטייל בנהריה: צלחות, כוסות, סכו״ם, מפות, בלונים, תשמישי קדושה ומארזים לאירועים. איסוף עצמי משלום הגליל 8 ומשלוחים.",
        CanonicalPath = "/",
        ImageUrl = AbsoluteUrl(baseUrl, "/hero-banner.png"),
        Heading = "הפרטים הקטנים של החגיגה הגדולה",
        BodyText = "חגיגה בסטייל מציעה צלחות, כוסות, סכו״ם, מפות, בלונים, תשמישי קדושה ומארזים לאירועים. החנות נמצאת בשלום הגליל 8, נהריה.",
        JsonLd = LocalBusinessJson(baseUrl),
    };

    private async Task<SeoPage> CategoryPageAsync(string baseUrl, int id)
    {
        var category = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (category == null || !category.IsActive)
        {
            return NotFoundPage($"/category/{id}", "הקטגוריה לא נמצאה");
        }

        var name = DisplayName(category.NameHe, category.NameEn);
        var description = $"קנו {name} לאירועים בחגיגה בסטייל. מבחר רחב של כלים חד פעמיים, מחירים נוחים, איסוף עצמי ומשלוחים.";
        return new SeoPage
        {
            Title = $"{name} לאירועים | חגיגה בסטייל",
            Description = description,
            CanonicalPath = $"/category/{id}",
            ImageUrl = AbsoluteUrl(baseUrl, category.ImageUrl) ?? AbsoluteUrl(baseUrl, "/hero-banner.png"),
            Heading = name,
            BodyText = description,
            JsonLd = BreadcrumbJson(baseUrl, ("דף הבית", "/"), ("קטגוריות", "/categories"), (name, $"/category/{id}")),
        };
    }

    private async Task<SeoPage> ProductPageAsync(string baseUrl, int id)
    {
        var product = await _db.Products.AsNoTracking().Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        if (product == null || !product.IsActive)
        {
            return NotFoundPage($"/product/{id}", "המוצר לא נמצא");
        }

        var name = DisplayName(product.NameHe, product.NameEn);
        var categoryName = DisplayName(product.Category.NameHe, product.Category.NameEn);
        var rawDescription = FirstNonEmpty(product.DescriptionHe, product.DescriptionEn);
        var description = Truncate(
            string.IsNullOrWhiteSpace(rawDescription)
                ? $"{name} מתוך קטגוריית {categoryName} בחגיגה בסטייל. מחיר ₪{product.Price:0.00}."
                : rawDescription,
            160);
        var image = AbsoluteUrl(baseUrl, product.ImageUrl)
                    ?? product.Images.Select(u => AbsoluteUrl(baseUrl, u)).FirstOrDefault(u => u != null)
                    ?? AbsoluteUrl(baseUrl, "/hero-banner.png");
        var inStock = product.StockQuantityStore + product.StockQuantityWarehouse > 0;
        var canonical = $"{baseUrl}/product/{id}";

        var productLd = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Product",
            ["name"] = name,
            ["description"] = description,
            ["image"] = image,
            ["sku"] = string.IsNullOrWhiteSpace(product.Barcode) ? product.Id.ToString() : product.Barcode,
            ["brand"] = new Dictionary<string, object?> { ["@type"] = "Brand", ["name"] = "חגיגה בסטייל" },
            ["offers"] = new Dictionary<string, object?>
            {
                ["@type"] = "Offer",
                ["url"] = canonical,
                ["priceCurrency"] = "ILS",
                ["price"] = product.Price.ToString("0.00"),
                ["availability"] = inStock ? "https://schema.org/InStock" : "https://schema.org/OutOfStock",
                ["itemCondition"] = "https://schema.org/NewCondition",
            },
        };

        return new SeoPage
        {
            Title = $"{name} | {categoryName} | חגיגה בסטייל",
            Description = description,
            CanonicalPath = $"/product/{id}",
            ImageUrl = image,
            Heading = name,
            BodyText = description,
            JsonLd = JsonSerializer.Serialize(new object[]
            {
                productLd,
                BreadcrumbObject(baseUrl, ("דף הבית", "/"), ("קטגוריות", "/categories"), (categoryName, $"/category/{product.CategoryId}"), (name, $"/product/{id}")),
            }, JsonLdOptions),
        };
    }

    private async Task<SeoPage> PackagePageAsync(string baseUrl, int id)
    {
        var package = await _db.Packages.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (package == null || !package.IsActive)
        {
            return NotFoundPage($"/package/{id}", "המארז לא נמצא");
        }

        var name = DisplayName(package.NameHe, package.NameEn);
        var rawDescription = FirstNonEmpty(package.DescriptionHe, package.DescriptionEn);
        var description = Truncate(
            string.IsNullOrWhiteSpace(rawDescription)
                ? $"{name} – מארז לאירוע מחגיגה בסטייל. מחיר ₪{package.Price:0.00}."
                : rawDescription,
            160);
        var image = AbsoluteUrl(baseUrl, package.ImageUrl) ?? AbsoluteUrl(baseUrl, "/hero-banner.png");
        var canonical = $"{baseUrl}/package/{id}";

        var productLd = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Product",
            ["name"] = name,
            ["description"] = description,
            ["image"] = image,
            ["sku"] = $"package-{package.Id}",
            ["brand"] = new Dictionary<string, object?> { ["@type"] = "Brand", ["name"] = "חגיגה בסטייל" },
            ["offers"] = new Dictionary<string, object?>
            {
                ["@type"] = "Offer",
                ["url"] = canonical,
                ["priceCurrency"] = "ILS",
                ["price"] = package.Price.ToString("0.00"),
                ["availability"] = "https://schema.org/InStock",
                ["itemCondition"] = "https://schema.org/NewCondition",
            },
        };

        return new SeoPage
        {
            Title = $"{name} | מארזים לאירועים | חגיגה בסטייל",
            Description = description,
            CanonicalPath = $"/package/{id}",
            ImageUrl = image,
            Heading = name,
            BodyText = description,
            JsonLd = JsonSerializer.Serialize(new object[]
            {
                productLd,
                BreadcrumbObject(baseUrl, ("דף הבית", "/"), ("מארזים", "/packages"), (name, $"/package/{id}")),
            }, JsonLdOptions),
        };
    }

    private string InjectSeo(string html, SeoPage page, string? nonce)
    {
        var baseUrl = GetBaseUrl();
        var canonical = page.CanonicalPath == "/" ? $"{baseUrl}/" : $"{baseUrl}{page.CanonicalPath}";
        var image = page.ImageUrl ?? AbsoluteUrl(baseUrl, "/hero-banner.png")!;
        var robots = page.NoIndex ? "noindex, nofollow" : "index, follow";
        var title = WebUtility.HtmlEncode(page.Title);
        var description = WebUtility.HtmlEncode(page.Description);

        html = TitleRegex.Replace(html, $"<title>{title}</title>", 1);
        html = DescriptionRegex.Replace(html, $"<meta name=\"description\" content=\"{description}\" />", 1);
        html = ExistingSeoTagsRegex.Replace(html, string.Empty);

        var seoHead = new StringBuilder();
        seoHead.AppendLine($"    <meta name=\"robots\" content=\"{robots}\" />");
        seoHead.AppendLine($"    <link rel=\"canonical\" href=\"{WebUtility.HtmlEncode(canonical)}\" />");
        seoHead.AppendLine($"    <meta property=\"og:type\" content=\"{(page.CanonicalPath.StartsWith("/product/") || page.CanonicalPath.StartsWith("/package/") ? "product" : "website")}\" />");
        seoHead.AppendLine($"    <meta property=\"og:locale\" content=\"he_IL\" />");
        seoHead.AppendLine($"    <meta property=\"og:site_name\" content=\"חגיגה בסטייל\" />");
        seoHead.AppendLine($"    <meta property=\"og:title\" content=\"{title}\" />");
        seoHead.AppendLine($"    <meta property=\"og:description\" content=\"{description}\" />");
        seoHead.AppendLine($"    <meta property=\"og:url\" content=\"{WebUtility.HtmlEncode(canonical)}\" />");
        seoHead.AppendLine($"    <meta property=\"og:image\" content=\"{WebUtility.HtmlEncode(image)}\" />");
        seoHead.AppendLine($"    <meta name=\"twitter:card\" content=\"summary_large_image\" />");
        seoHead.AppendLine($"    <meta name=\"twitter:title\" content=\"{title}\" />");
        seoHead.AppendLine($"    <meta name=\"twitter:description\" content=\"{description}\" />");
        seoHead.AppendLine($"    <meta name=\"twitter:image\" content=\"{WebUtility.HtmlEncode(image)}\" />");
        if (!string.IsNullOrWhiteSpace(page.JsonLd))
        {
            var nonceAttr = string.IsNullOrWhiteSpace(nonce) ? "" : $" nonce=\"{WebUtility.HtmlEncode(nonce)}\"";
            seoHead.AppendLine($"    <script type=\"application/ld+json\"{nonceAttr}>{page.JsonLd}</script>");
        }

        if (html.Contains("<!--seo-head-->", StringComparison.Ordinal))
            html = html.Replace("<!--seo-head-->", seoHead.ToString().TrimEnd());
        else
            html = html.Replace("</head>", seoHead + "</head>");

        var fallback =
            $"<div id=\"root\"><main><h1>{WebUtility.HtmlEncode(page.Heading)}</h1><p>{WebUtility.HtmlEncode(page.BodyText)}</p></main></div>";
        html = RootRegex.Replace(html, fallback, 1);
        return html;
    }

    private string LocalBusinessJson(string baseUrl)
    {
        var data = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Store",
            ["name"] = "חגיגה בסטייל",
            ["alternateName"] = "Hagiga BaStyle",
            ["url"] = baseUrl + "/",
            ["image"] = AbsoluteUrl(baseUrl, "/hero-banner.png"),
            ["telephone"] = "+972-50-3208666",
            ["email"] = "service@hagigabestyle.co.il",
            ["address"] = new Dictionary<string, object?>
            {
                ["@type"] = "PostalAddress",
                ["streetAddress"] = "שלום הגליל 8",
                ["addressLocality"] = "נהריה",
                ["addressCountry"] = "IL",
            },
            ["openingHoursSpecification"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["@type"] = "OpeningHoursSpecification",
                    ["dayOfWeek"] = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday" },
                    ["opens"] = "09:00",
                    ["closes"] = "19:00",
                },
                new Dictionary<string, object?>
                {
                    ["@type"] = "OpeningHoursSpecification",
                    ["dayOfWeek"] = "Friday",
                    ["opens"] = "09:00",
                    ["closes"] = "14:00",
                },
            },
        };
        return JsonSerializer.Serialize(data, JsonLdOptions);
    }

    private string BreadcrumbJson(string baseUrl, params (string Name, string Path)[] items) =>
        JsonSerializer.Serialize(BreadcrumbObject(baseUrl, items), JsonLdOptions);

    private static Dictionary<string, object?> BreadcrumbObject(string baseUrl, params (string Name, string Path)[] items)
    {
        var list = items.Select((item, index) => new Dictionary<string, object?>
        {
            ["@type"] = "ListItem",
            ["position"] = index + 1,
            ["name"] = item.Name,
            ["item"] = item.Path == "/" ? $"{baseUrl}/" : $"{baseUrl}{item.Path}",
        }).ToArray();

        return new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "BreadcrumbList",
            ["itemListElement"] = list,
        };
    }

    private static SeoPage NotFoundPage(string path, string heading) => new()
    {
        Title = $"{heading} | חגיגה בסטייל",
        Description = heading,
        CanonicalPath = path,
        NoIndex = true,
        StatusCode = StatusCodes.Status404NotFound,
        Heading = heading,
        BodyText = "חזרו לדף הבית של חגיגה בסטייל.",
    };

    private static bool IsPrivatePath(string path) =>
        path.StartsWith("/admin", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/cart", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/checkout", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/order-confirmation", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/search", StringComparison.OrdinalIgnoreCase);

    private static string NormalizePath(string rawPath)
    {
        var path = string.IsNullOrWhiteSpace(rawPath) ? "/" : rawPath.Trim();
        if (path.Length > 1) path = path.TrimEnd('/');
        return path;
    }

    private static string DisplayName(string? hebrew, string? english) =>
        FirstNonEmpty(hebrew, english) ?? "חגיגה בסטייל";

    private static string? FirstNonEmpty(params string?[] values) =>
        values.Select(v => v?.Trim()).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string Truncate(string value, int max)
    {
        var text = Regex.Replace(value, "\\s+", " ").Trim();
        if (text.Length <= max) return text;
        return text[..(max - 1)].TrimEnd() + "…";
    }

    private static string? AbsoluteUrl(string baseUrl, string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return url;
        return url.StartsWith('/') ? baseUrl + url : $"{baseUrl}/{url}";
    }

    private sealed class SeoPage
    {
        public string Title { get; init; } = "חגיגה בסטייל";
        public string Description { get; init; } = "חגיגה בסטייל - מוצרים חד פעמיים, תשמישי קדושה ומארזים לאירועים";
        public string CanonicalPath { get; init; } = "/";
        public string? ImageUrl { get; init; }
        public bool NoIndex { get; set; }
        public int StatusCode { get; init; } = StatusCodes.Status200OK;
        public string? JsonLd { get; init; }
        public string Heading { get; init; } = "חגיגה בסטייל";
        public string BodyText { get; init; } = "מוצרים חד פעמיים, תשמישי קדושה ומארזים לאירועים";
    }
}
