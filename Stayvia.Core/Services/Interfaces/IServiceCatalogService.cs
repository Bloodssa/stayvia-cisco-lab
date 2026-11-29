using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IServiceCatalogService
    {
        Task<ServiceResult<IReadOnlyList<ServiceCatalogItem>>> ListAsync();
        Task<ServiceResult<IReadOnlyList<ServiceAdminListItem>>> ListAdminAsync(string? search);
        Task<ServiceResult<ServiceCatalogItem>> GetByIdAsync(long serviceId);
        Task<ServiceResult<long>> CreateAsync(CreateServiceRequest request);
        Task<ServiceResult<bool>> UpdateAsync(UpdateServiceRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long serviceId);
        Task<ServiceResult<bool>> NameExistsAsync(string name, long? excludeId = null);
    }
}
