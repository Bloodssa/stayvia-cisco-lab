using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IGuestPortalService
    {
        Task<ServiceResult<GuestOverviewDto>> GetOverviewAsync();
        Task<ServiceResult<GuestBookingsPageDto>> GetBookingsAsync(string? tab, int page = 1, int pageSize = 10);
        Task<ServiceResult<GuestBookingDetailsDto>> GetBookingDetailsAsync(long reservationId);
        Task<ServiceResult<GuestTransactionHistoryDto>> GetTransactionHistoryAsync(DateOnly? from, DateOnly? to);
        Task<ServiceResult<GuestRoomBrowseResultDto>> SearchRoomsForGuestAsync(DateOnly? checkIn, DateOnly? checkOut, int? guests, long? roomTypeId, string? sort);
        Task<ServiceResult<GuestRoomDetailDto>> GetRoomForGuestAsync(long roomId, DateOnly? checkIn, DateOnly? checkOut, int? guests);
    }
}

