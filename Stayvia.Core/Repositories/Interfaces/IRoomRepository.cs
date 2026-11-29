using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IRoomRepository
    {
        Task<IReadOnlyList<RoomListItem>> GetAllAsync();
        Task<Room?> GetByIdAsync(long id);
        /// <summary>Creates room + images in a single transaction. Returns new room_id.</summary>
        Task<long> CreateAsync(Room room, List<string> imagePaths);
        Task<bool> UpdateAsync(Room room);
        Task<bool> DeleteAsync(long id);
        Task<bool> RoomNumberExistsAsync(string roomNumber, long? excludeId = null);
    }
}

