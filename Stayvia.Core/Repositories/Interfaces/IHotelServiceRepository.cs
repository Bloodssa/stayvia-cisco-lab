using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IHotelServiceRepository
    {
        Task<IReadOnlyList<ServiceListItem>> GetAllAsync();
        Task<Service?> GetByIdAsync(long id);
        Task<bool> NameExistsAsync(string name, long? excludeId = null);
        Task<int> CountUsageAsync(long id);
        Task<long> CreateAsync(Service service);
        Task<bool> UpdateAsync(Service service);
        Task<bool> DeleteAsync(long id);
    }
}

