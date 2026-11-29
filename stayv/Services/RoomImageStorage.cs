namespace stayv.Services;

public sealed class RoomImageStorage
{
    public const int MaxFilesPerRoom = 10;
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly string _webRoot;
    private readonly string _uploadsRoomsRoot;

    public RoomImageStorage(IWebHostEnvironment env)
    {
        _webRoot = Path.GetFullPath(env.WebRootPath);
        _uploadsRoomsRoot = Path.GetFullPath(Path.Combine(_webRoot, "uploads", "rooms"))
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(_uploadsRoomsRoot);
    }

    public string? ValidateFiles(IReadOnlyList<IFormFile> files, int existingCount = 0)
    {
        if (files.Count == 0)
            return null;

        if (files.Count > MaxFilesPerRoom)
            return $"You can upload at most {MaxFilesPerRoom} photos at a time.";

        if (existingCount + files.Count > MaxFilesPerRoom)
            return $"A room can have up to {MaxFilesPerRoom} photos.";

        foreach (var file in files)
        {
            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                return "Only JPG, PNG, or WEBP photos are allowed.";

            if (file.Length <= 0)
                return "One of the selected photos is empty.";

            if (file.Length > MaxFileSizeBytes)
                return "Each photo must be 5 MB or smaller.";
        }

        return null;
    }

    public async Task<string> SaveAsync(long roomId, IFormFile file)
    {
        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException("Only JPG, PNG, or WEBP photos are allowed.");

        if (file.Length <= 0 || file.Length > MaxFileSizeBytes)
            throw new InvalidOperationException("Each photo must be 5 MB or smaller.");

        await using var stream = file.OpenReadStream();
        using var ms = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(ms);
        byte[] bytes = ms.ToArray();

        if (!LooksLikeImage(bytes))
            throw new InvalidOperationException("One of the selected files is not a valid JPG, PNG, or WEBP image.");

        string roomFolder = Path.GetFullPath(Path.Combine(_uploadsRoomsRoot, roomId.ToString()));
        if (!roomFolder.StartsWith(_uploadsRoomsRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid upload path.");

        Directory.CreateDirectory(roomFolder);

        string fileName = $"{Guid.NewGuid():N}{ext}";
        string fullPath = Path.GetFullPath(Path.Combine(roomFolder, fileName));
        if (!fullPath.StartsWith(_uploadsRoomsRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid upload path.");

        await File.WriteAllBytesAsync(fullPath, bytes);
        return $"uploads/rooms/{roomId}/{fileName}";
    }

    public void Delete(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return;

        string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        string fullPath = Path.GetFullPath(Path.Combine(_webRoot, normalized));

        if (!fullPath.StartsWith(_uploadsRoomsRoot, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            if (File.Exists(fullPath))
                File.Delete(fullPath);

            string? dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir)
                && dir.StartsWith(_uploadsRoomsRoot, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(dir)
                && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
            }
        }
        catch
        {
            // Ignore file lock or missing file errors
        }
    }

    private static bool LooksLikeImage(byte[] b)
    {
        if (b.Length < 12)
            return false;

        bool jpeg = b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
        bool png = b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
        bool webp = b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                 && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';

        return jpeg || png || webp;
    }
}

