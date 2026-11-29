using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IReportService
    {
        Task<ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>> GetMonthlyRevenueByRoomTypeAsync(DateOnly fromMonth, DateOnly toMonth);
    }
}

