namespace Hagigabestyle.API.Services;

public static class ImageFileGuard
{
    public static async Task<(bool Ok, string Extension, string? Error)> ValidateAsync(IFormFile file)
    {
        if (file.Length <= 0)
            return (false, "", "לא נבחר קובץ.");

        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length));
        if (read < 12)
            return (false, "", "הקובץ אינו תמונה תקינה.");

        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return (true, ".jpg", null);
        if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
            return (true, ".png", null);
        if (header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38)
            return (true, ".gif", null);
        if (header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
            && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return (true, ".webp", null);

        return (false, "", "סוג קובץ לא נתמך. העלה תמונת JPG, PNG, WEBP או GIF.");
    }
}
