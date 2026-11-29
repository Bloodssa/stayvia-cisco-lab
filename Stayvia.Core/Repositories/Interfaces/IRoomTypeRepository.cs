using db1.Entities;

namespace db1.Repositories.Interfaces
{
    public interface IRoomTypeRepository
    {
        Task<IReadOnlyList<RoomType>> GetAllAsync();
        Task<RoomType?> GetByIdAsync(long id);
        Task<long> CreateAsync(RoomType roomType);
        Task<bool> UpdateAsync(RoomType roomType);
        Task<bool> DeleteAsync(long id);
        Task<bool> NameExistsAsync(string name, long? excludeId = null);
    }
}

