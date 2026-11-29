using db1.Entities;
using db1.Entities.Dto;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Interfaces
{
    public interface IReservationServiceLineRepository
    {
        Task<IReadOnlyList<ReservationServiceLineDto>> GetByReservationAsync(long reservationId);
        Task<IReadOnlyList<ReservationServiceLineDto>> GetByStatusAsync(string? status);
        Task<ReservationServiceLineDto?> GetByIdAsync(long id);
        Task<long> AddAsync(StayServiceLine line, SqlConnection conn, SqlTransaction tx);
        Task<bool> UpdateStatusAsync(long id, string status, string? notes = null);
        Task<int> BulkUpdatePendingStatusAsync(long reservationId, string newStatus, SqlConnection conn, SqlTransaction tx);
        Task<bool> DeletePendingAsync(long id);
    }
}
