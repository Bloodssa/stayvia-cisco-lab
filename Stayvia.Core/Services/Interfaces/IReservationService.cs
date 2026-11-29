using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IReservationService
    {
        Task<ServiceResult<IReadOnlyList<ReservationListItem>>> ListAsync(string? search, string? status, string? paymentFilter = null, int limit = 200);
        Task<ServiceResult<ReservationDetailsDto>> GetDetailsAsync(long reservationId);
        Task<ServiceResult<ReservationSummary>> CreateAsync(CreateReservationRequest request);
        Task<ServiceResult<bool>> UpdateAsync(UpdateReservationRequest request);
        Task<ServiceResult<bool>> ConfirmAsync(long reservationId);
        Task<ServiceResult<bool>> CheckInAsync(long reservationId);
        Task<ServiceResult<bool>> CheckOutAsync(long reservationId);
        Task<ServiceResult<bool>> CancelAsync(long reservationId);
        Task<ServiceResult<bool>> DeleteAsync(long reservationId);
        Task<ServiceResult<decimal>> RecalculateTotalAsync(long reservationId);
        Task<ServiceResult<bool>> AddServiceAsync(long reservationId, long serviceId, int quantity);
        Task<ServiceResult<bool>> UpdateServiceQuantityAsync(long reservationId, long reservationServiceId, int newQuantity);
        Task<ServiceResult<bool>> RemoveServiceAsync(long reservationId, long reservationServiceId);
        Task<ServiceResult<PricingResult>> ComputePricingAsync(long roomId, DateTime checkIn, DateTime checkOut, IReadOnlyList<ReservationServiceLine> services);
        Task<ServiceResult<IReadOnlyList<AvailableRoomItem>>> GetAvailableRoomsAsync(DateTime checkIn, DateTime checkOut, long? excludeReservationId = null);
        Task<ServiceResult<IReadOnlyList<ServiceCatalogItem>>> GetServicesAsync();
        Task<ServiceResult<IReadOnlyList<GuestListItem>>> GetGuestsAsync(string? search);
        Task<ServiceResult<GuestListItem>> CreateWalkInGuestAsync(CreateWalkInGuestRequest request);
    }
}
