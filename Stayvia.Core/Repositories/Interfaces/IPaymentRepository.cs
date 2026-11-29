using db1.Entities.Dto;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Interfaces
{
    public interface IPaymentRepository
    {
        Task<IReadOnlyList<PaymentListItem>> GetByReservationIdAsync(long reservationId);
        Task<decimal> GetTotalPaidAsync(long reservationId);
        Task<decimal> SumPaidAsync(long reservationId, SqlConnection conn, SqlTransaction tx);
        Task<long> AddAsync(long reservationId, string paymentName, string paymentMethod, decimal amountPaid);
        Task<long> AddWithDateAsync(long reservationId, string paymentName, string paymentMethod, DateTime paymentDate, decimal amountPaid, SqlConnection? conn = null, SqlTransaction? tx = null);
        Task<bool> DeleteAsync(long paymentId);
        Task<PaymentListItem?> GetByIdAsync(long paymentId);
        Task<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)> ListAsync(string? search, string? method, DateTime? fromDate, DateTime? toExclusiveDate, int limit = 200);
        Task<PaymentSummaryAggregate> GetSummaryAsync(string? search, DateTime? fromDate, DateTime? toExclusiveDate);
    }
}

