using db1.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;

namespace stayv.Helpers;

public static class RoomPhotoHelper
{
    public static string? Resolve(string? path, IWebHostEnvironment env, IRoomImageStorage imageStorage)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        var clean = path.Replace('\\', '/').TrimStart('/');
        if (clean.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
        {
            var wwwrootPath = Path.Combine(env.WebRootPath, clean.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(wwwrootPath) ? $"/{clean}" : null;
        }

        try
        {
            if (!File.Exists(imageStorage.GetFullPath(path))) return null;
        }
        catch
        {
            return null;
        }

        var url = string.Join("/",
            clean.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString));

        return $"/room-images/{url}";
    }
}

