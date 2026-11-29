using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IServiceRequestService
    {
        Task<ServiceResult<IReadOnlyList<ReservationServiceLineDto>>> GetByStatusAsync(string? status);
        Task<ServiceResult<IReadOnlyDictionary<string, int>>> GetStatusCountsAsync();
        Task<ServiceResult<long>> RequestAsync(long reservationId, long serviceId, int quantity, string? notes = null);
        Task<ServiceResult<bool>> ApproveAsync(long reservationServiceId);
        Task<ServiceResult<bool>> DeclineAsync(long reservationServiceId, string? reason = null);
        Task<ServiceResult<bool>> CancelRequestAsync(long reservationServiceId);
    }
}

