using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IServiceCatalogRepository
    {
        Task<IReadOnlyList<ServiceCatalogItem>> ListCatalogAsync();
        Task<IReadOnlyList<ServiceAdminListItem>> ListAdminAsync(string? search);
        Task<ServiceCatalogItem?> GetByIdAsync(long serviceId);
        Task<bool> NameExistsAsync(string name, long? excludeId = null);
        Task<long> CreateAsync(string name, decimal price);
        Task<bool> UpdateAsync(long serviceId, string name, decimal price);
        Task<int> GetUsageCountAsync(long serviceId);
        Task<bool> DeleteAsync(long serviceId);
    }
}

