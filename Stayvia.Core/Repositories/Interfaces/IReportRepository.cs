using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IReportRepository
    {
        Task<IReadOnlyList<MonthlyRoomTypeRevenue>> GetMonthlyRevenueByRoomTypeAsync(DateOnly fromMonth, DateOnly toMonth);
    }
}

