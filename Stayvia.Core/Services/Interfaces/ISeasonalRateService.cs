using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface ISeasonalRateService
    {
        Task<ServiceResult<IReadOnlyList<SeasonalRateListItem>>> GetAllAsync(long? roomTypeId = null);
        Task<ServiceResult<SeasonalRate>> GetByIdAsync(long id);
        Task<ServiceResult<IReadOnlyList<long>>> CreateAsync(SaveSeasonalRateRequest request);
        Task<ServiceResult<bool>> UpdateAsync(long id, SaveSeasonalRateRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);
    }
}

