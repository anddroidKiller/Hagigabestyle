namespace Hagigabestyle.API.Services;

/// <summary>
/// Resolves directories for user-uploaded files. When UploadsPath / UPLOADS_PATH is set
/// (e.g. Railway volume), files survive container redeploys.
/// </summary>
public static class UserUploadStorage
{
    public const string ProductUrlPrefix = "/uploads/products";
    public const string AdminImageUrlPrefix = "/images/uploads";

    public static string? GetConfiguredRoot(IConfiguration config) =>
        config["UploadsPath"] ?? Environment.GetEnvironmentVariable("UPLOADS_PATH");

    public static string GetProductUploadDirectory(IConfiguration config, IWebHostEnvironment env)
    {
        var root = GetConfiguredRoot(config);
        if (!string.IsNullOrWhiteSpace(root))
            return Path.Combine(root, "products");

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        return Path.Combine(webRoot, "uploads", "products");
    }

    public static string GetAdminImageUploadDirectory(IConfiguration config, IWebHostEnvironment env)
    {
        var root = GetConfiguredRoot(config);
        if (!string.IsNullOrWhiteSpace(root))
            return Path.Combine(root, "images");

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        return Path.Combine(webRoot, "images", "uploads");
    }
}