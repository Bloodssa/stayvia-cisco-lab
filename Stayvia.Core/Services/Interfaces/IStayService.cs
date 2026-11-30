using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IStayService
    {
        Task<ServiceResult<PagedResult<ReservationRowDto>>> SearchAsync(ReservationQuery query);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetMyBookingsAsync(string? status = null);
        Task<ServiceResult<ReservationBill>> GetBillAsync(long reservationId);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetArrivalsAsync(DateOnly from, DateOnly to);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetArrivalsAsync(DateOnly date, bool includeCompleted);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetDeparturesAsync(DateOnly from, DateOnly to);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetDeparturesAsync(DateOnly date, bool includeCompleted);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOverdueArrivalsAsync(DateOnly today);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOverdueDeparturesAsync(DateOnly today);
        Task<ServiceResult<int>> CountPendingArrivalsAsync(DateOnly date);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOccupiedOnDateAsync(DateOnly date);
        Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetRecentAsync(int count = 5);
        Task<ServiceResult<IReadOnlyDictionary<string, int>>> GetStatusCountsAsync();
        Task<ServiceResult<IReadOnlyList<long>>> GetUnavailableRoomIdsAsync(DateOnly checkIn, DateOnly checkOut, long? excludeReservationId = null);
        Task<ServiceResult<DashboardStatsDto>> GetDashboardStatsAsync();
        Task<ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>> GetRevenueByRoomTypeAsync(DateOnly? from, DateOnly? to);

        Task<ServiceResult<StayQuoteResult>> QuoteAsync(long roomId, DateOnly checkIn, DateOnly checkOut, int numGuests, IReadOnlyList<(long ServiceId, int Quantity)>? addOns = null, long? excludeReservationId = null);
        Task<ServiceResult<ActiveCheckInDto?>> GetActiveCheckInAsync(long? userId = null);
        Task<ServiceResult<long>> RequestAsync(GuestReservationRequest request);
        Task<ServiceResult<long>> CreateWalkInAsync(StaffReservationRequest request);
        Task<ServiceResult<bool>> ConfirmAsync(long reservationId);
        Task<ServiceResult<string?>> UpdateStayAsync(long reservationId, long roomId, DateOnly checkIn, DateOnly checkOut, int numGuests);
        Task<ServiceResult<string>> CancelAsync(long reservationId, string? reason = null);
        Task<ServiceResult<bool>> CheckInAsync(long reservationId);
        Task<ServiceResult<bool>> CheckOutAsync(long reservationId);
    }
}

