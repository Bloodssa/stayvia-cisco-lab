using db1.Entities.Dto;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Interfaces
{
    public interface IReservationRepository
    {
        Task<IReadOnlyList<ReservationListItem>> ListAsync(string? search, string? status, string? paymentFilter, int limit);
        Task<ReservationDetailsDto?> GetDetailsByIdAsync(long reservationId);
        Task<long> CreateAsync(
            long guestUserId,
            long roomId,
            DateTime checkIn,
            DateTime checkOut,
            decimal totalAmount,
            string status,
            IReadOnlyList<ReservationServiceLine> services);
        Task<bool> UpdateAsync(UpdateReservationRequest request, decimal totalAmount);
        Task<bool> ChangeStatusAsync(long reservationId, string expectedCurrentStatus, string newStatus, string? newRoomStatus = null, long? roomId = null);
        Task<bool> DeleteAsync(long reservationId);
        Task<int> GetPaymentCountAsync(long reservationId);
        Task<bool> RecalculateTotalAsync(long reservationId, decimal newTotal);
        Task<IReadOnlyList<AvailableRoomItem>> GetAvailableRoomsAsync(DateTime checkIn, DateTime checkOut, long? excludeReservationId = null);
        Task<bool> IsRoomOverlappingAsync(long roomId, DateTime checkIn, DateTime checkOut, SqlTransaction tx, long? excludeReservationId = null);
        Task<IReadOnlyList<ServiceCatalogItem>> GetServicesAsync();
        Task<IReadOnlyList<GuestListItem>> GetGuestsAsync(string? search);
        Task<decimal> AddReservationServiceAsync(long reservationId, long serviceId, int quantity, decimal roomTotal);
        Task<decimal> UpdateReservationServiceQuantityAsync(long reservationId, long reservationServiceId, int newQuantity, decimal roomTotal);
        Task<decimal> RemoveReservationServiceAsync(long reservationId, long reservationServiceId, decimal roomTotal);
    }
}
