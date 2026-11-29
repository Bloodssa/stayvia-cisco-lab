using db1.Entities;

namespace db1.Repositories.Interfaces
{
    public interface IRoomImageRepository
    {
        Task<IReadOnlyList<RoomImage>> GetByRoomIdAsync(long roomId);
        Task<RoomImage?> GetByIdAsync(long imageId);
        Task<int> CountByRoomAsync(long roomId);
        Task<long> AddAsync(long roomId, string imagePath, bool isPrimary);
        /// <summary>Deletes image record and returns the deleted image_path.</summary>
        Task<string> DeleteAsync(long imageId);
        /// <summary>Sets the given image as primary; clears all others for that room. Single transaction.</summary>
        Task SetPrimaryAsync(long roomId, long imageId);
        /// <summary>Promotes the oldest remaining image to primary (called after primary is deleted).</summary>
        Task PromoteOldestAsync(long roomId);
    }
}
