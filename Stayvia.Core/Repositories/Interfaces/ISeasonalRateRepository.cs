using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface ISeasonalRateRepository
    {
        Task<IReadOnlyList<SeasonalRateListItem>> GetAllAsync(long? roomTypeId, DateOnly today);
        Task<SeasonalRate?> GetByIdAsync(long id);
        Task<IReadOnlyList<SeasonalRate>> GetActiveForRangeAsync(DateOnly from, DateOnly to);
        Task<IReadOnlyList<SeasonalRate>> FindOverlapsAsync(long roomTypeId, DateOnly start, DateOnly end, long? excludeId = null);
        Task<IReadOnlyList<long>> CreateManyAsync(IEnumerable<SeasonalRate> rates);
        Task<bool> UpdateAsync(SeasonalRate rate);
        Task<bool> UpdateStatusAsync(long id, string status, DateTime? changedAt, string? reason);
        Task<bool> DeleteAsync(long id);
    }
}

