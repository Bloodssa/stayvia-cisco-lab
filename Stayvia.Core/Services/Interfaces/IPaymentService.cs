using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IPaymentService
    {
        Task<ServiceResult<IReadOnlyList<PaymentListItem>>> GetByReservationIdAsync(long reservationId);
        Task<ServiceResult<PaymentListItem>> AddAsync(AddPaymentRequest request);
        Task<ServiceResult<long>> RecordAsync(long reservationId, string type, string method, decimal amount, DateOnly date);
        Task<ServiceResult<bool>> DeleteAsync(long paymentId);
        Task<ServiceResult<bool>> DeletePaymentAsync(long paymentId);
        Task<ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>> ListAsync(string? search, string? method, DateTime? fromDate, DateTime? toExclusiveDate, int limit = 200);
        Task<ServiceResult<PaymentSummaryAggregate>> GetSummaryAsync(string? search, DateTime? fromDate, DateTime? toExclusiveDate);
    }
}
