using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IRoomTypeRepository
    {
        Task<IReadOnlyList<RoomType>> GetAllAsync();
        Task<IReadOnlyList<RoomTypeListItem>> GetAllWithCountsAsync();
        Task<RoomType?> GetByIdAsync(long id);
        Task<bool> NameExistsAsync(string name, long? excludeId = null);
        Task<int> CountRoomsAsync(long roomTypeId);
        Task<int> CountSeasonalRatesAsync(long roomTypeId);
        Task<long> CreateAsync(RoomType roomType);
        Task<bool> UpdateAsync(RoomType roomType);
        Task<bool> DeleteAsync(long id);
    }
}
