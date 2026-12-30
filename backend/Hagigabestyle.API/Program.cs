using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Hagigabestyle.API.Data;
using Hagigabestyle.API.Middleware;
using Hagigabestyle.API.Services;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Development.local.json", optional: true, reloadOnChange: true);
}

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

builder.Host.UseSerilog();

// Database - prefer DATABASE_URL (public) over DATABASE_PRIVATE_URL (internal)
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? Environment.GetEnvironmentVariable("DATABASE_PRIVATE_URL");
string connectionString;

if (!string.IsNullOrEmpty(databaseUrl) && databaseUrl.StartsWith("postgresql://"))
{
    var uri = new Uri(databaseUrl);
    var userInfo = uri.UserInfo.Split(':', 2);
    connectionString = $"Host={uri.Host};Port={uri.Port};Database={uri.AbsolutePath.TrimStart('/')};Username={userInfo[0]};Password={(userInfo.Length > 1 ? userInfo[1] : "")};SSL Mode=Require;Trust Server Certificate=true";
    Log.Information("Using DATABASE_URL -> Host={Host}", uri.Host);
}
else
{
    connectionString = builder.Configuration.GetConnectionString("DefaultConnection")!;
    Log.Warning("No DATABASE_URL found, falling back to appsettings (localhost)");
}
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString)
           // HasData with `new List<string>()` for the empty Images column triggers a false-positive
           // PendingModelChangesWarning in EF Core 10. The seed values are deterministic; suppress it.
           .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be configured and at least 32 characters.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

// Services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<PackageService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddHostedService<PendingOrderCleanupService>();
builder.Services.AddSingleton<OrderNotificationService>();
builder.Services.AddSingleton<TranzilaService>();
builder.Services.AddHttpClient<HypPayService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<PdfService>();
builder.Services.AddScoped<SiteSettingsService>();
builder.Services.AddScoped<CouponService>();
builder.Services.AddScoped<PromotionPopupService>();
builder.Services.AddScoped<PromotionDealService>();
builder.Services.AddScoped<SeoService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("public-write", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Controllers + JSON
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
            ??
            [
                "http://localhost:5173",
                "http://localhost:3000",
                "https://www.hagigabestyle.co.il",
                "https://hagigabestyle.co.il"
            ];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddOpenApi();

var app = builder.Build();

// Auto-migrate and seed on startup (with retry for Railway cold starts)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    var retries = 10;
    for (var i = 0; i < retries; i++)
    {
        try
        {
            db.Database.Migrate();
            break;
        }
        catch (Exception ex) when (i < retries - 1)
        {
            Log.Warning("Database not ready (attempt {Attempt}/{Total}): {Message}", i + 1, retries, ex.Message);
            Thread.Sleep(3000);
        }
    }

    EnsureAdminFromConfiguration(db, app.Configuration);

    if (app.Environment.IsDevelopment())
        app.MapOpenApi();
}

app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
    context.Items["CspNonce"] = nonce;
    context.Response.Headers["Content-Security-Policy"] =
        $"default-src 'self'; img-src 'self' data: blob: https:; script-src 'self' 'wasm-unsafe-eval' 'nonce-{nonce}' https://www.googletagmanager.com https://tagmanager.google.com; style-src 'self' 'unsafe-inline' https://www.googletagmanager.com https://tagmanager.google.com https://fonts.googleapis.com; font-src 'self' data: https://fonts.gstatic.com; connect-src 'self' https://www.googletagmanager.com https://www.google.com https://*.google-analytics.com https://*.analytics.google.com https://*.googletagmanager.com; frame-src https://www.googletagmanager.com; frame-ancestors 'none'; base-uri 'self'; form-action 'self' https://pay.hyp.co.il https://direct.tranzila.com";
    if (context.Request.IsHttps)
        context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

    var host = context.Request.Host.Host;
    if (string.Equals(host, "hagigabestyle.co.il", StringComparison.OrdinalIgnoreCase))
    {
        var target = $"https://www.hagigabestyle.co.il{context.Request.Path}{context.Request.QueryString}";
        context.Response.Redirect(target, permanent: true);
        return;
    }

    await next();
});
app.UseMiddleware<ExceptionMiddleware>();
app.UseCors("AllowFrontend");
app.UseRateLimiter();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
});

// Internal design preview pages must not be publicly crawlable.
app.Use(async (context, next) =>
{
    if (SeoService.IsPreviewHtmlPath(context.Request.Path.Value))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync("Not found");
        return;
    }

    await next();
});

// Static files must come before auth/routing.
// Do not use default files: "/" must go through the SEO fallback so crawlers
// receive a unique title, description, canonical URL and structured data.
app.UseStaticFiles();

// Serve user-uploaded files from a configurable path (e.g. Railway volume mount).
// When UploadsPath is set, files saved by the upload endpoint live there and are
// served at /uploads/* — surviving redeploys when the path is a persistent volume.
var uploadsPath = builder.Configuration["UploadsPath"]
    ?? Environment.GetEnvironmentVariable("UPLOADS_PATH");
if (!string.IsNullOrWhiteSpace(uploadsPath))
{
    Directory.CreateDirectory(uploadsPath);
    app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsPath),
        RequestPath = "/uploads"
    });

    var adminImagesDir = Path.Combine(uploadsPath, "images");
    Directory.CreateDirectory(adminImagesDir);
    app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(adminImagesDir),
        RequestPath = "/images/uploads"
    });
    Log.Information(
        "Serving persistent uploads from {Path} at /uploads and /images/uploads",
        uploadsPath);
}

app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    var blocked = HttpMethods.IsPost(context.Request.Method) &&
                  (path.Equals("/api/orders", StringComparison.OrdinalIgnoreCase)
                   || path.Equals("/api/promotion-popup/subscribe", StringComparison.OrdinalIgnoreCase)
                   || path.Equals("/api/coupons/validate", StringComparison.OrdinalIgnoreCase));
    blocked = blocked || (HttpMethods.IsGet(context.Request.Method)
                          && path.StartsWith("/api/payments/hyp-go/", StringComparison.OrdinalIgnoreCase));

    if (blocked && context.User.IsInRole("Admin") == false)
    {
        var settings = context.RequestServices.GetRequiredService<SiteSettingsService>();
        var row = await settings.GetAsync();
        if (row.IsMaintenanceMode)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new { message = "האתר במצב תחזוקה." });
            return;
        }
    }

    await next();
});
app.MapControllers();
app.MapGet("/index.html", () => Results.Redirect("/", permanent: true));
app.MapFallback(async (HttpContext context, SeoService seo) =>
{
    await seo.WriteSpaHtmlAsync(context);
});

var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [STARTUP] Hagigabestyle API — Serilog + stdout. Port {port}");
Console.Out.Flush();
Log.Information("App starting on port {Port}", port);
app.Run($"http://0.0.0.0:{port}");

static void EnsureAdminFromConfiguration(AppDbContext db, IConfiguration config)
{
    var username = config["Admin:Username"]?.Trim();
    var password = config["Admin:Password"];
    var fullName = config["Admin:FullName"]?.Trim();

    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
    {
        if (!db.AdminUsers.Any())
            Log.Warning("No admin users in database. Set Admin__Username and Admin__Password (env vars or local secrets).");
        return;
    }

    fullName = string.IsNullOrWhiteSpace(fullName) ? "מנהל המערכת" : fullName;

    var user = db.AdminUsers.FirstOrDefault(u => u.Username == username);
    if (user != null)
    {
        if (user.FullName != fullName)
        {
            user.FullName = fullName;
            db.SaveChanges();
        }
        return;
    }

    if (user == null)
    {
        if (db.AdminUsers.Any())
        {
            Log.Warning(
                "Admin user {Username} not found; other admin accounts exist — password not changed. Set Admin__Username to match an existing user or manage users in the database.",
                username);
            return;
        }

        db.AdminUsers.Add(new Hagigabestyle.API.Models.AdminUser
        {
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            FullName = fullName
        });
        db.SaveChanges();
        Log.Information("Created admin user {Username}.", username);
    }
}
