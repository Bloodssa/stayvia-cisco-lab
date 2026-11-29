using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IRoomRepository
    {
        Task<IReadOnlyList<RoomListItem>> GetAllAsync(long? roomTypeId = null, int? floor = null, string? status = null);
        Task<Room?> GetByIdAsync(long id);
        Task<RoomDetails?> GetDetailsAsync(long id);
        Task<IReadOnlyList<int>> GetFloorsAsync();
        /// <summary>Creates room + images in a single transaction. Returns new room_id.</summary>
        Task<long> CreateAsync(Room room, List<string> imagePaths);
        Task<bool> UpdateAsync(Room room);
        Task<bool> DeleteAsync(long id);
        Task<bool> RoomNumberExistsAsync(string roomNumber, long? excludeId = null);
        Task<int> CountReservationsAsync(long roomId);
    }
}
