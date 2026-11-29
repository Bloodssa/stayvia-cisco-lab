using db1.Services.Interfaces;

namespace Stayvia.Core.Services.Implementation
{
    public class RoomImageStorage : IRoomImageStorage
    {
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxFileSizeBytes = 5 * 1024 * 1024;

        private readonly string _baseFolder;

        public RoomImageStorage(string baseFolder)
        {
            // full path with a trailing separator, so the traversal check below can't be fooled by "RoomImages2"
            _baseFolder = Path.GetFullPath(baseFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(_baseFolder);
        }

        public string GetFullPath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return string.Empty;
            return Path.Combine(_baseFolder, relativePath);
        }

        public async Task<string> SaveAsync(string sourceFilePath)
        {
            string ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                throw new InvalidOperationException($"File type '{ext}' is not allowed. Allowed: jpg, jpeg, png, webp.");

            var info = new FileInfo(sourceFilePath);
            if (!info.Exists)
                throw new FileNotFoundException("Source image file not found.", sourceFilePath);
            if (info.Length > MaxFileSizeBytes)
                throw new InvalidOperationException($"File '{info.Name}' exceeds the 5 MB limit.");

            byte[] bytes = await File.ReadAllBytesAsync(sourceFilePath);
            if (!LooksLikeImage(bytes))
                throw new InvalidOperationException($"'{info.Name}' is not a valid image file.");

            string fileName = $"{Guid.NewGuid()}{ext}";
            string fullPath = Path.GetFullPath(Path.Combine(_baseFolder, fileName));
            if (!fullPath.StartsWith(_baseFolder, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Invalid file path.");

            await File.WriteAllBytesAsync(fullPath, bytes);
            return fileName;   // relative path stored in the database
        }

        public async Task DeleteAsync(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return;

            string fullPath = Path.GetFullPath(Path.Combine(_baseFolder, relativePath));
            if (!fullPath.StartsWith(_baseFolder, StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                if (File.Exists(fullPath))
                    await Task.Run(() => File.Delete(fullPath));
            }
            catch
            {
                // ignore: file may already be gone or locked
            }
        }

        private static bool LooksLikeImage(byte[] b)
        {
            if (b.Length < 12) return false;

            bool jpeg = b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
            bool png = b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
            bool webp = b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                     && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';

            return jpeg || png || webp;
        }
    }
}