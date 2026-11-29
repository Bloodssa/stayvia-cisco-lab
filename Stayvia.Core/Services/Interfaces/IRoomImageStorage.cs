namespace db1.Services.Interfaces
{
    public interface IRoomImageStorage
    {
        /// <summary>Saves a source file to the image store. Returns the relative path.</summary>
        Task<string> SaveAsync(string sourceFilePath);

        /// <summary>Deletes the file at the given relative path. Silently ignores missing files.</summary>
        Task DeleteAsync(string relativePath);

        /// <summary>Returns the absolute path for a stored relative path.</summary>
        string GetFullPath(string relativePath);
    }
}

