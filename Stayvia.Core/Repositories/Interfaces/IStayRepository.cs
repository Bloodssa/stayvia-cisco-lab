using db1.Entities;
using db1.Entities.Dto;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Interfaces
{
    public interface IStayRepository
    {
        Task<PagedResult<ReservationRowDto>> SearchAsync(ReservationQuery query);
        Task<IReadOnlyList<ReservationRowDto>> GetByUserAsync(long userId, string? status = null);
        Task<ReservationRowDto?> GetDetailsAsync(long id);
        Task<IReadOnlyList<ReservationRowDto>> GetArrivalsAsync(DateOnly from, DateOnly to);
        Task<IReadOnlyList<ReservationRowDto>> GetArrivalsAsync(DateOnly date, bool includeCompleted);
        Task<IReadOnlyList<ReservationRowDto>> GetDeparturesAsync(DateOnly from, DateOnly to);
        Task<IReadOnlyList<ReservationRowDto>> GetDeparturesAsync(DateOnly date, bool includeCompleted);
        Task<IReadOnlyList<ReservationRowDto>> GetOverdueArrivalsAsync(DateOnly today);
        Task<IReadOnlyList<ReservationRowDto>> GetOverdueDeparturesAsync(DateOnly today);
        Task<int> CountPendingArrivalsAsync(DateOnly date);
        Task<IReadOnlyList<ReservationRowDto>> GetOccupiedOnDateAsync(DateOnly date);
        Task<IReadOnlyList<ReservationRowDto>> GetRecentAsync(int count);
        Task<IReadOnlyDictionary<string, int>> GetStatusCountsAsync();
        Task<IReadOnlyList<long>> GetUnavailableRoomIdsAsync(DateOnly checkIn, DateOnly checkOut, long? excludeReservationId = null);
        Task<bool> HasOverlapAsync(long roomId, DateOnly checkIn, DateOnly checkOut, long? excludeId, SqlConnection conn, SqlTransaction tx);
        Task<long> CreateAsync(Reservation reservation, SqlConnection conn, SqlTransaction tx);
        Task<bool> UpdateStayAsync(long id, long roomId, DateOnly checkIn, DateOnly checkOut, int numGuests, decimal totalAmount, SqlConnection conn, SqlTransaction tx);
        Task<bool> UpdateStatusAsync(long id, string status, SqlConnection conn, SqlTransaction tx);
        Task<bool> UpdateRoomStatusAsync(long roomId, string status, SqlConnection conn, SqlTransaction tx);
        Task<DashboardStatsDto> GetDashboardStatsAsync(DateOnly today, DateOnly monthStart, DateOnly nextMonthStart);
        Task<IReadOnlyList<RoomTypeRevenueItem>> GetRevenueByRoomTypeAsync(DateOnly? from, DateOnly? to);
    }
}

