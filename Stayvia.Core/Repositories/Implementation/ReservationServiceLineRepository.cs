using System.Data;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class ReservationServiceLineRepository : IReservationServiceLineRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public ReservationServiceLineRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectCols = @"
            rs.reservation_service_id,
            rs.reservation_id,
            rs.service_id,
            s.[name] AS service_name,
            s.price AS unit_price,
            rs.quantity,
            rs.subtotal,
            rs.[status],
            rs.requested_at,
            rs.notes,
            LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) AS guest_name,
            rm.room_number";

        private const string FromJoin = @"
            FROM reservation_services rs
            INNER JOIN services s ON s.service_id = rs.service_id
            INNER JOIN reservations res ON res.reservation_id = rs.reservation_id
            INNER JOIN users u ON u.user_id = res.user_id
            INNER JOIN rooms rm ON rm.room_id = res.room_id";

        public async Task<IReadOnlyList<ReservationServiceLineDto>> GetByReservationAsync(long reservationId)
        {
            string sql = $@"
                SELECT {SelectCols}
                {FromJoin}
                WHERE rs.reservation_id = @resId
                ORDER BY rs.requested_at DESC, rs.reservation_service_id DESC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;

            var list = new List<ReservationServiceLineDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(Map(reader));
            return list;
        }

        public async Task<IReadOnlyList<ReservationServiceLineDto>> GetByStatusAsync(string? status)
        {
            string sql = string.IsNullOrWhiteSpace(status) || string.Equals(status, "All", StringComparison.OrdinalIgnoreCase)
                ? $"SELECT {SelectCols} {FromJoin} ORDER BY rs.requested_at DESC, rs.reservation_service_id DESC;"
                : $"SELECT {SelectCols} {FromJoin} WHERE rs.[status] = @status ORDER BY rs.requested_at DESC, rs.reservation_service_id DESC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                cmd.Parameters.Add("@status", SqlDbType.VarChar, 10).Value = status.Trim();

            var list = new List<ReservationServiceLineDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(Map(reader));
            return list;
        }

        public async Task<ReservationServiceLineDto?> GetByIdAsync(long id)
        {
            string sql = $"SELECT {SelectCols} {FromJoin} WHERE rs.reservation_service_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<long> AddAsync(StayServiceLine line, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = @"
                INSERT INTO reservation_services (reservation_id, service_id, quantity, subtotal, [status], requested_at, notes)
                OUTPUT INSERTED.reservation_service_id
                VALUES (@resId, @svcId, @qty, @subtotal, @status, @requestedAt, @notes);";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = line.ReservationId;
            cmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = line.ServiceId;
            cmd.Parameters.Add("@qty", SqlDbType.Int).Value = line.Quantity;

            var pSub = cmd.Parameters.Add("@subtotal", SqlDbType.Decimal);
            pSub.Precision = 10;
            pSub.Scale = 2;
            pSub.Value = line.Subtotal;

            cmd.Parameters.Add("@status", SqlDbType.VarChar, 10).Value = line.Status;
            cmd.Parameters.Add("@requestedAt", SqlDbType.DateTime2).Value = line.RequestedAt;
            cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 255).Value = (object?)line.Notes ?? DBNull.Value;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> UpdateStatusAsync(long id, string status, string? notes = null)
        {
            const string sql = @"
                UPDATE reservation_services
                SET [status] = @status,
                    notes    = COALESCE(@notes, notes)
                WHERE reservation_service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 10).Value = status;
            cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 255).Value = (object?)notes ?? DBNull.Value;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<int> BulkUpdatePendingStatusAsync(long reservationId, string newStatus, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = @"
                UPDATE reservation_services
                SET [status] = @status
                WHERE reservation_id = @resId AND [status] = 'Pending';";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 10).Value = newStatus;
            return await cmd.ExecuteNonQueryAsync();
        }

        public async Task<bool> DeletePendingAsync(long id)
        {
            const string sql = "DELETE FROM reservation_services WHERE reservation_service_id = @id AND [status] = 'Pending';";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        private static ReservationServiceLineDto Map(SqlDataReader r) => new(
            ReservationServiceId: r.GetInt64(0),
            ReservationId: r.GetInt64(1),
            ServiceId: r.GetInt64(2),
            ServiceName: r.GetString(3),
            UnitPrice: r.GetDecimal(4),
            Quantity: r.GetInt32(5),
            Subtotal: r.GetDecimal(6),
            Status: r.GetString(7),
            RequestedAt: r.GetDateTime(8),
            Notes: r.IsDBNull(9) ? null : r.GetString(9),
            GuestName: r.GetString(10),
            RoomNumber: r.GetString(11));
    }
}
