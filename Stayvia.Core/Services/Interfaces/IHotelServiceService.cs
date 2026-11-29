using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IHotelServiceService
    {
        Task<ServiceResult<IReadOnlyList<ServiceListItem>>> GetAllAsync();
        Task<ServiceResult<Service>> GetByIdAsync(long id);
        Task<ServiceResult<long>> CreateAsync(SaveServiceRequest request);
        Task<ServiceResult<bool>> UpdateAsync(long id, SaveServiceRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);
    }
}

