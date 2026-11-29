using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IPricingService
    {
        bool IsWeekend(DateOnly date);
        (decimal Rate, string Kind, string? SeasonName) NightlyRate(RoomType roomType, DateOnly date, IEnumerable<SeasonalRate> seasonalRates);
        decimal LowestCurrentRate(RoomType roomType, IEnumerable<SeasonalRate> seasonalRates, DateOnly today);
        Task<ServiceResult<decimal>> LowestCurrentRateAsync(long roomTypeId);
        Task<ServiceResult<StayQuote>> QuoteAsync(long roomTypeId, DateOnly checkIn, DateOnly checkOut, IEnumerable<(long serviceId, int qty)>? services = null);
        Task<ServiceResult<IReadOnlyList<SeasonalRate>>> GetActiveForRangeAsync(DateOnly from, DateOnly to);
    }
}

