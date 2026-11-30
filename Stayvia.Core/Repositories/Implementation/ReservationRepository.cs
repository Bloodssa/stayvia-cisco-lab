using db1.Data;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using System.Data;

namespace db1.Repositories.Implementation
{
    public class ReservationRepository : IReservationRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public ReservationRepository(ISqlConnectionFactory factory) => _factory = factory;

        public async Task<IReadOnlyList<ReservationListItem>> ListAsync(string? search, string? status, string? paymentFilter, int limit)
        {
            const string baseSql = @"
                SELECT TOP (@limit)
                    r.reservation_id,
                    LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) AS full_name,
                    ISNULL(NULLIF(u.contact_number, ''), '-') AS contact_number,
                    ISNULL(u.email, '-') AS email,
                    rm.room_number,
                    rt.name AS room_type_name,
                    r.check_in_date,
                    r.check_out_date,
                    DATEDIFF(day, r.check_in_date, r.check_out_date) AS nights,
                    r.status,
                    r.total_amount,
                    ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) AS amount_paid
                FROM reservations r
                JOIN users u ON u.user_id = r.user_id
                JOIN rooms rm ON rm.room_id = r.room_id
                JOIN room_types rt ON rt.room_type_id = rm.room_type_id
                WHERE 1=1
                  AND (@search IS NULL OR r.reservation_id = TRY_CAST(@search AS BIGINT)
                       OR LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) LIKE '%' + @search + '%'
                       OR u.contact_number LIKE '%' + @search + '%'
                       OR rm.room_number LIKE '%' + @search + '%')
                  AND (@status IS NULL OR r.status = @status)
                  AND (@paymentFilter IS NULL
                       OR (@paymentFilter = 'Unpaid' AND ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) = 0)
                       OR (@paymentFilter = 'Partially paid' AND ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) > 0 AND ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) < r.total_amount)
                       OR (@paymentFilter = 'Paid in full' AND ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) >= r.total_amount))
                ORDER BY r.date_booked DESC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(baseSql, conn);
            cmd.Parameters.Add("@limit", SqlDbType.Int).Value = limit;
            cmd.Parameters.Add("@search", SqlDbType.NVarChar, 100).Value = string.IsNullOrWhiteSpace(search) ? DBNull.Value : (object)search.Trim();
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = string.IsNullOrWhiteSpace(status) || status.StartsWith("All") ? DBNull.Value : (object)status.Trim();

            string? pFilter = null;
            if (!string.IsNullOrWhiteSpace(paymentFilter) && !paymentFilter.StartsWith("All"))
            {
                if (paymentFilter.Equals("Paid", StringComparison.OrdinalIgnoreCase) || paymentFilter.Equals("Paid in full", StringComparison.OrdinalIgnoreCase))
                    pFilter = "Paid in full";
                else if (paymentFilter.Equals("Partially paid", StringComparison.OrdinalIgnoreCase) || paymentFilter.Equals("Partial", StringComparison.OrdinalIgnoreCase))
                    pFilter = "Partially paid";
                else if (paymentFilter.Equals("Unpaid", StringComparison.OrdinalIgnoreCase))
                    pFilter = "Unpaid";
            }
            cmd.Parameters.Add("@paymentFilter", SqlDbType.VarChar, 20).Value = pFilter is null ? DBNull.Value : (object)pFilter;

            var list = new List<ReservationListItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapListItem(reader));
            return list;
        }

        private static ReservationListItem MapListItem(SqlDataReader r) => new(
            r.GetInt64(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            r.GetString(5),
            r.GetDateTime(6),
            r.GetDateTime(7),
            r.GetInt32(8),
            r.GetString(9),
            r.GetDecimal(10),
            r.GetDecimal(11));

        public async Task<ReservationDetailsDto?> GetDetailsByIdAsync(long reservationId)
        {
            const string mainSql = @"
                SELECT
                    r.reservation_id,
                    r.user_id,
                    LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) AS full_name,
                    ISNULL(NULLIF(u.contact_number, ''), '-') AS contact_number,
                    ISNULL(u.email, '-') AS email,
                    r.room_id,
                    rm.room_number,
                    rt.name AS room_type_name,
                    r.check_in_date,
                    r.check_out_date,
                    DATEDIFF(day, r.check_in_date, r.check_out_date) AS nights,
                    r.status,
                    r.date_booked,
                    r.total_amount,
                    ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = r.reservation_id), 0) AS amount_paid
                FROM reservations r
                JOIN users u ON u.user_id = r.user_id
                JOIN rooms rm ON rm.room_id = r.room_id
                JOIN room_types rt ON rt.room_type_id = rm.room_type_id
                WHERE r.reservation_id = @id;";

            const string servicesSql = @"
                SELECT
                    rs.reservation_service_id,
                    rs.service_id,
                    s.name AS service_name,
                    s.price AS unit_price,
                    rs.quantity,
                    rs.subtotal
                FROM reservation_services rs
                JOIN services s ON s.service_id = rs.service_id
                WHERE rs.reservation_id = @id
                ORDER BY rs.reservation_service_id ASC;";

            const string paymentsSql = @"
                SELECT
                    payment_id,
                    reservation_id,
                    payment_name,
                    payment_method,
                    payment_date,
                    amount_paid
                FROM payments
                WHERE reservation_id = @id
                ORDER BY payment_date ASC, payment_id ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();

            ReservationDetailsDto? dto = null;
            await using (var cmd = new SqlCommand(mainSql, conn))
            {
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                await using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    dto = new ReservationDetailsDto(
                        reader.GetInt64(0),
                        reader.GetInt64(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.GetInt64(5),
                        reader.GetString(6),
                        reader.GetString(7),
                        reader.GetDateTime(8),
                        reader.GetDateTime(9),
                        reader.GetInt32(10),
                        reader.GetString(11),
                        reader.GetDateTime(12),
                        reader.GetDecimal(13),
                        reader.GetDecimal(14),
                        Array.Empty<ReservationServiceDetailItem>(),
                        Array.Empty<PaymentListItem>());
                }
            }

            if (dto == null) return null;

            var servicesList = new List<ReservationServiceDetailItem>();
            await using (var cmd = new SqlCommand(servicesSql, conn))
            {
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    servicesList.Add(new ReservationServiceDetailItem(
                        reader.GetInt64(0),
                        reader.GetInt64(1),
                        reader.GetString(2),
                        reader.GetDecimal(3),
                        reader.GetInt32(4),
                        reader.GetDecimal(5)));
                }
            }

            var paymentsList = new List<PaymentListItem>();
            await using (var cmd = new SqlCommand(paymentsSql, conn))
            {
                cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    paymentsList.Add(new PaymentListItem(
                        reader.GetInt64(0),
                        reader.GetInt64(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.GetDateTime(4),
                        reader.GetDecimal(5)));
                }
            }

            return dto with { Services = servicesList, Payments = paymentsList };
        }

        public async Task<IReadOnlyList<AvailableRoomItem>> GetAvailableRoomsAsync(DateTime checkIn, DateTime checkOut, long? excludeReservationId = null)
        {
            const string sql = @"
                SELECT
                    rm.room_id,
                    rm.room_number,
                    rt.name AS room_type_name,
                    rt.room_type_id,
                    rm.floor_number,
                    rt.max_occupancy,
                    rt.base_week_day_rate,
                    rt.base_week_end_rate,
                    rm.status
                FROM rooms rm
                JOIN room_types rt ON rt.room_type_id = rm.room_type_id
                WHERE rm.status <> 'Maintenance'
                  AND NOT EXISTS (
                      SELECT 1 FROM reservations rv
                      WHERE rv.room_id = rm.room_id
                        AND (@excludeId IS NULL OR rv.reservation_id <> @excludeId)
                        AND rv.status NOT IN ('Cancelled','CheckedOut')
                        AND rv.check_in_date < @checkOut
                        AND rv.check_out_date > @checkIn
                  )
                ORDER BY rm.room_number;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.Date;
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.Date;
            cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeReservationId.HasValue ? (object)excludeReservationId.Value : DBNull.Value;

            var list = new List<AvailableRoomItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapAvailableRoom(reader));
            return list;
        }

        private static AvailableRoomItem MapAvailableRoom(SqlDataReader r) => new(
            r.GetInt64(0),
            r.GetString(1),
            r.GetString(2),
            r.GetInt64(3),
            r.GetInt16(4),
            r.GetByte(5),
            r.GetDecimal(6),
            r.GetDecimal(7),
            r.GetString(8));

        public async Task<bool> IsRoomOverlappingAsync(long roomId, DateTime checkIn, DateTime checkOut, SqlTransaction tx, long? excludeReservationId = null)
        {
            const string sql = @"
                SELECT COUNT(1) FROM reservations WITH (UPDLOCK, HOLDLOCK)
                WHERE room_id = @roomId
                  AND (@excludeId IS NULL OR reservation_id <> @excludeId)
                  AND status NOT IN ('Cancelled','CheckedOut')
                  AND check_in_date < @checkOut
                  AND check_out_date > @checkIn;";

            await using var cmd = new SqlCommand(sql, tx.Connection, tx);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.Date;
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.Date;
            cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeReservationId.HasValue ? (object)excludeReservationId.Value : DBNull.Value;
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        public async Task<long> CreateAsync(
            long guestUserId,
            long roomId,
            DateTime checkIn,
            DateTime checkOut,
            decimal totalAmount,
            string status,
            IReadOnlyList<ReservationServiceLine> services)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
            try
            {
                // 1) Lock the room row with UPDLOCK, HOLDLOCK
                const string lockRoomSql = "SELECT room_id FROM rooms WITH (UPDLOCK, HOLDLOCK) WHERE room_id = @roomId;";
                await using (var lockCmd = new SqlCommand(lockRoomSql, conn, tx))
                {
                    lockCmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
                    var locked = await lockCmd.ExecuteScalarAsync();
                    if (locked == null)
                        throw new InvalidOperationException("ROOM_NOT_FOUND");
                }

                // 2) Overlap check
                bool overlaps = await IsRoomOverlappingAsync(roomId, checkIn, checkOut, tx, null);
                if (overlaps)
                    throw new InvalidOperationException("OVERLAP");

                // 3) INSERT reservation
                const string insertRes = @"
                    INSERT INTO reservations (user_id, room_id, check_in_date, check_out_date, status, total_amount)
                    OUTPUT INSERTED.reservation_id
                    VALUES (@userId, @roomId, @checkIn, @checkOut, @status, @total);";

                long reservationId;
                await using (var cmd = new SqlCommand(insertRes, conn, tx))
                {
                    cmd.Parameters.Add("@userId", SqlDbType.BigInt).Value = guestUserId;
                    cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
                    cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.Date;
                    cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.Date;
                    cmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = status;

                    var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
                    pTotal.Precision = 10;
                    pTotal.Scale = 2;
                    pTotal.Value = totalAmount;

                    reservationId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                }

                // 4) INSERT services
                if (services.Count > 0)
                {
                    const string insertSvc = @"
                        INSERT INTO reservation_services (reservation_id, service_id, quantity, subtotal)
                        SELECT @resId, s.service_id, @qty, s.price * @qty
                        FROM services s
                        WHERE s.service_id = @svcId;";

                    foreach (var svc in services)
                    {
                        await using var svcCmd = new SqlCommand(insertSvc, conn, tx);
                        svcCmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                        svcCmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = svc.ServiceId;
                        svcCmd.Parameters.Add("@qty", SqlDbType.Int).Value = svc.Quantity;
                        await svcCmd.ExecuteNonQueryAsync();
                    }
                }

                await tx.CommitAsync();
                return reservationId;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateAsync(UpdateReservationRequest request, decimal totalAmount)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
            try
            {
                // 1) Lock the room row with UPDLOCK, HOLDLOCK
                const string lockRoomSql = "SELECT room_id FROM rooms WITH (UPDLOCK, HOLDLOCK) WHERE room_id = @roomId;";
                await using (var lockCmd = new SqlCommand(lockRoomSql, conn, tx))
                {
                    lockCmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = request.RoomId;
                    var locked = await lockCmd.ExecuteScalarAsync();
                    if (locked == null)
                        throw new InvalidOperationException("ROOM_NOT_FOUND");
                }

                // 2) Overlap check excluding current reservation
                bool overlaps = await IsRoomOverlappingAsync(request.RoomId, request.CheckInDate, request.CheckOutDate, tx, request.ReservationId);
                if (overlaps)
                    throw new InvalidOperationException("OVERLAP");

                // 3) Stale-status update
                const string updateSql = @"
                    UPDATE reservations
                    SET room_id = @roomId,
                        check_in_date = @checkIn,
                        check_out_date = @checkOut,
                        total_amount = @total
                    WHERE reservation_id = @id AND status = @expectedStatus;";

                int rows;
                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = request.ReservationId;
                    cmd.Parameters.Add("@expectedStatus", SqlDbType.VarChar, 20).Value = request.ExpectedStatus;
                    cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = request.RoomId;
                    cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = request.CheckInDate.Date;
                    cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = request.CheckOutDate.Date;

                    var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
                    pTotal.Precision = 10;
                    pTotal.Scale = 2;
                    pTotal.Value = totalAmount;

                    rows = await cmd.ExecuteNonQueryAsync();
                }

                if (rows == 0)
                    throw new InvalidOperationException("STALE_STATUS");

                // 4) Replace services
                const string deleteServicesSql = "DELETE FROM reservation_services WHERE reservation_id = @id;";
                await using (var delCmd = new SqlCommand(deleteServicesSql, conn, tx))
                {
                    delCmd.Parameters.Add("@id", SqlDbType.BigInt).Value = request.ReservationId;
                    await delCmd.ExecuteNonQueryAsync();
                }

                if (request.Services.Count > 0)
                {
                    const string insertSvc = @"
                        INSERT INTO reservation_services (reservation_id, service_id, quantity, subtotal)
                        SELECT @resId, s.service_id, @qty, s.price * @qty
                        FROM services s
                        WHERE s.service_id = @svcId;";

                    foreach (var svc in request.Services)
                    {
                        await using var svcCmd = new SqlCommand(insertSvc, conn, tx);
                        svcCmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = request.ReservationId;
                        svcCmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = svc.ServiceId;
                        svcCmd.Parameters.Add("@qty", SqlDbType.Int).Value = svc.Quantity;
                        await svcCmd.ExecuteNonQueryAsync();
                    }
                }

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> ChangeStatusAsync(long reservationId, string expectedCurrentStatus, string newStatus, string? newRoomStatus = null, long? roomId = null)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
            try
            {
                const string updateResSql = @"
                    UPDATE reservations
                    SET status = @newStatus
                    WHERE reservation_id = @id AND status = @expectedStatus;";

                int rows;
                await using (var cmd = new SqlCommand(updateResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    cmd.Parameters.Add("@expectedStatus", SqlDbType.VarChar, 20).Value = expectedCurrentStatus;
                    cmd.Parameters.Add("@newStatus", SqlDbType.VarChar, 20).Value = newStatus;
                    rows = await cmd.ExecuteNonQueryAsync();
                }

                if (rows == 0)
                    throw new InvalidOperationException("STALE_STATUS");

                if (!string.IsNullOrEmpty(newRoomStatus) && roomId.HasValue)
                {
                    const string updateRoomSql = "UPDATE rooms SET status = @status WHERE room_id = @roomId;";
                    await using var roomCmd = new SqlCommand(updateRoomSql, conn, tx);
                    roomCmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = newRoomStatus;
                    roomCmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId.Value;
                    await roomCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> DeleteAsync(long reservationId)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
            try
            {
                const string delSvcSql = "DELETE FROM reservation_services WHERE reservation_id = @id;";
                await using (var svcCmd = new SqlCommand(delSvcSql, conn, tx))
                {
                    svcCmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    await svcCmd.ExecuteNonQueryAsync();
                }

                const string delResSql = "DELETE FROM reservations WHERE reservation_id = @id;";
                int rows;
                await using (var resCmd = new SqlCommand(delResSql, conn, tx))
                {
                    resCmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    rows = await resCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return rows > 0;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<int> GetPaymentCountAsync(long reservationId)
        {
            const string sql = "SELECT COUNT(1) FROM payments WHERE reservation_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> RecalculateTotalAsync(long reservationId, decimal newTotal)
        {
            const string sql = "UPDATE reservations SET total_amount = @total WHERE reservation_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
            var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
            pTotal.Precision = 10;
            pTotal.Scale = 2;
            pTotal.Value = newTotal;
            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<IReadOnlyList<ServiceCatalogItem>> GetServicesAsync()
        {
            const string sql = "SELECT service_id, name, price FROM services ORDER BY name;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            var list = new List<ServiceCatalogItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(new ServiceCatalogItem(reader.GetInt64(0), reader.GetString(1), reader.GetDecimal(2)));
            return list;
        }

        public async Task<IReadOnlyList<GuestListItem>> GetGuestsAsync(string? search)
        {
            const string sql = @"
                SELECT TOP 100 user_id, LTRIM(RTRIM(CONCAT(first_name, ' ', last_name))) AS full_name, username, email, contact_number
                FROM users
                WHERE [role] = 'Guest'
                  AND (@search IS NULL
                       OR LTRIM(RTRIM(CONCAT(first_name, ' ', last_name))) LIKE '%' + @search + '%'
                       OR username LIKE '%' + @search + '%'
                       OR email LIKE '%' + @search + '%'
                       OR contact_number LIKE '%' + @search + '%')
                ORDER BY first_name, last_name;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@search", SqlDbType.NVarChar, 100).Value =
                string.IsNullOrWhiteSpace(search) ? DBNull.Value : (object)search.Trim();

            var list = new List<GuestListItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(new GuestListItem(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4)));
            return list;
        }

        public async Task<IReadOnlyList<(DateTime Start, DateTime End, decimal Multiplier, string Name)>> GetSeasonalRatesForTypeAsync(long roomTypeId, SqlConnection conn)
        {
            const string sql = @"
                SELECT start_date, end_date, rate_multiplier, name
                FROM seasonal_rates
                WHERE room_type_id = @typeId;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@typeId", SqlDbType.BigInt).Value = roomTypeId;
            var list = new List<(DateTime, DateTime, decimal, string)>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add((reader.GetDateTime(0), reader.GetDateTime(1), reader.GetDecimal(2), reader.GetString(3)));
            return list;
        }

        public async Task<(long RoomTypeId, decimal WeekDay, decimal WeekEnd)?> GetRoomRatesAsync(long roomId, SqlConnection conn)
        {
            const string sql = @"
                SELECT rt.room_type_id, rt.base_week_day_rate, rt.base_week_end_rate
                FROM rooms rm JOIN room_types rt ON rt.room_type_id = rm.room_type_id
                WHERE rm.room_id = @roomId;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return (reader.GetInt64(0), reader.GetDecimal(1), reader.GetDecimal(2));
            return null;
        }

        public async Task<Dictionary<long, decimal>> GetServicePricesAsync(IEnumerable<long> serviceIds, SqlConnection conn)
        {
            var ids = string.Join(",", serviceIds.Select(id => id.ToString()));
            if (string.IsNullOrEmpty(ids)) return new();
            string sql = $"SELECT service_id, price FROM services WHERE service_id IN ({ids});";
            await using var cmd = new SqlCommand(sql, conn);
            var dict = new Dictionary<long, decimal>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                dict[reader.GetInt64(0)] = reader.GetDecimal(1);
            return dict;
        }

        public async Task<string?> GetRoomStatusAsync(long roomId, SqlConnection conn)
        {
            const string sql = "SELECT status FROM rooms WHERE room_id = @roomId;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            var result = await cmd.ExecuteScalarAsync();
            return result?.ToString();
        }

        public async Task<decimal> AddReservationServiceAsync(long reservationId, long serviceId, int quantity, decimal roomTotal)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                const string checkResSql = @"
                    SELECT status, total_amount, ISNULL((SELECT SUM(amount_paid) FROM payments WHERE reservation_id = r.reservation_id), 0)
                    FROM reservations r WITH (UPDLOCK, HOLDLOCK)
                    WHERE r.reservation_id = @id;";
                string status;
                decimal amountPaid;
                await using (var cmd = new SqlCommand(checkResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                        throw new InvalidOperationException("NOT_FOUND");
                    status = reader.GetString(0);
                    amountPaid = reader.GetDecimal(2);
                }

                if (status is not ("Pending" or "Confirmed" or "CheckedIn"))
                    throw new InvalidOperationException("STALE_STATUS");

                const string getServiceSql = "SELECT price FROM services WHERE service_id = @svcId;";
                decimal unitPrice;
                await using (var cmd = new SqlCommand(getServiceSql, conn, tx))
                {
                    cmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = serviceId;
                    var obj = await cmd.ExecuteScalarAsync();
                    if (obj == null || obj == DBNull.Value)
                        throw new InvalidOperationException("SERVICE_NOT_FOUND");
                    unitPrice = Convert.ToDecimal(obj);
                }

                const string findExistingSvcSql = @"
                    SELECT reservation_service_id, quantity
                    FROM reservation_services WITH (UPDLOCK, HOLDLOCK)
                    WHERE reservation_id = @resId AND service_id = @svcId;";
                long? existingRsId = null;
                int existingQty = 0;
                await using (var cmd = new SqlCommand(findExistingSvcSql, conn, tx))
                {
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    cmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = serviceId;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        existingRsId = reader.GetInt64(0);
                        existingQty = reader.GetInt32(1);
                    }
                }

                int finalQty = existingRsId.HasValue ? existingQty + quantity : quantity;
                if (finalQty > 20)
                    throw new InvalidOperationException("MAX_QTY_EXCEEDED");
                if (finalQty < 1)
                    throw new InvalidOperationException("INVALID_QTY");

                decimal subtotal = Math.Round(unitPrice * finalQty, 2, MidpointRounding.AwayFromZero);

                if (existingRsId.HasValue)
                {
                    const string updateSvcSql = @"
                        UPDATE reservation_services
                        SET quantity = @qty, subtotal = @subtotal
                        WHERE reservation_service_id = @rsId;";
                    await using var cmd = new SqlCommand(updateSvcSql, conn, tx);
                    cmd.Parameters.Add("@qty", SqlDbType.Int).Value = finalQty;
                    var pSubtotal = cmd.Parameters.Add("@subtotal", SqlDbType.Decimal);
                    pSubtotal.Precision = 10;
                    pSubtotal.Scale = 2;
                    pSubtotal.Value = subtotal;
                    cmd.Parameters.Add("@rsId", SqlDbType.BigInt).Value = existingRsId.Value;
                    await cmd.ExecuteNonQueryAsync();
                }
                else
                {
                    const string insertSvcSql = @"
                        INSERT INTO reservation_services (reservation_id, service_id, quantity, subtotal)
                        VALUES (@resId, @svcId, @qty, @subtotal);";
                    await using var cmd = new SqlCommand(insertSvcSql, conn, tx);
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    cmd.Parameters.Add("@svcId", SqlDbType.BigInt).Value = serviceId;
                    cmd.Parameters.Add("@qty", SqlDbType.Int).Value = finalQty;
                    var pSubtotal = cmd.Parameters.Add("@subtotal", SqlDbType.Decimal);
                    pSubtotal.Precision = 10;
                    pSubtotal.Scale = 2;
                    pSubtotal.Value = subtotal;
                    await cmd.ExecuteNonQueryAsync();
                }

                const string sumSvcSql = "SELECT ISNULL(SUM(subtotal), 0) FROM reservation_services WHERE reservation_id = @resId;";
                decimal servicesTotal;
                await using (var cmd = new SqlCommand(sumSvcSql, conn, tx))
                {
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    servicesTotal = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                decimal newTotal = roomTotal + servicesTotal;
                if (newTotal < amountPaid)
                    throw new InvalidOperationException($"PAYMENT_CONFLICT:{newTotal}:{amountPaid}");

                const string updateResSql = "UPDATE reservations SET total_amount = @total WHERE reservation_id = @id;";
                await using (var cmd = new SqlCommand(updateResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
                    pTotal.Precision = 10;
                    pTotal.Scale = 2;
                    pTotal.Value = newTotal;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return newTotal;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<decimal> UpdateReservationServiceQuantityAsync(long reservationId, long reservationServiceId, int newQuantity, decimal roomTotal)
        {
            if (newQuantity < 1 || newQuantity > 20)
                throw new InvalidOperationException("INVALID_QTY");

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                const string checkResSql = @"
                    SELECT status, total_amount, ISNULL((SELECT SUM(amount_paid) FROM payments WHERE reservation_id = r.reservation_id), 0)
                    FROM reservations r WITH (UPDLOCK, HOLDLOCK)
                    WHERE r.reservation_id = @id;";
                string status;
                decimal amountPaid;
                await using (var cmd = new SqlCommand(checkResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                        throw new InvalidOperationException("NOT_FOUND");
                    status = reader.GetString(0);
                    amountPaid = reader.GetDecimal(2);
                }

                if (status is not ("Pending" or "Confirmed" or "CheckedIn"))
                    throw new InvalidOperationException("STALE_STATUS");

                const string getPriceSql = @"
                    SELECT s.price
                    FROM reservation_services rs WITH (UPDLOCK, HOLDLOCK)
                    JOIN services s ON s.service_id = rs.service_id
                    WHERE rs.reservation_service_id = @rsId AND rs.reservation_id = @resId;";
                decimal unitPrice;
                await using (var cmd = new SqlCommand(getPriceSql, conn, tx))
                {
                    cmd.Parameters.Add("@rsId", SqlDbType.BigInt).Value = reservationServiceId;
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    var obj = await cmd.ExecuteScalarAsync();
                    if (obj == null || obj == DBNull.Value)
                        throw new InvalidOperationException("SERVICE_LINE_NOT_FOUND");
                    unitPrice = Convert.ToDecimal(obj);
                }

                decimal subtotal = Math.Round(unitPrice * newQuantity, 2, MidpointRounding.AwayFromZero);

                const string updateSvcSql = @"
                    UPDATE reservation_services
                    SET quantity = @qty, subtotal = @subtotal
                    WHERE reservation_service_id = @rsId AND reservation_id = @resId;";
                await using (var cmd = new SqlCommand(updateSvcSql, conn, tx))
                {
                    cmd.Parameters.Add("@qty", SqlDbType.Int).Value = newQuantity;
                    var pSubtotal = cmd.Parameters.Add("@subtotal", SqlDbType.Decimal);
                    pSubtotal.Precision = 10;
                    pSubtotal.Scale = 2;
                    pSubtotal.Value = subtotal;
                    cmd.Parameters.Add("@rsId", SqlDbType.BigInt).Value = reservationServiceId;
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    await cmd.ExecuteNonQueryAsync();
                }

                const string sumSvcSql = "SELECT ISNULL(SUM(subtotal), 0) FROM reservation_services WHERE reservation_id = @resId;";
                decimal servicesTotal;
                await using (var cmd = new SqlCommand(sumSvcSql, conn, tx))
                {
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    servicesTotal = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                decimal newTotal = roomTotal + servicesTotal;
                if (newTotal < amountPaid)
                    throw new InvalidOperationException($"PAYMENT_CONFLICT:{newTotal}:{amountPaid}");

                const string updateResSql = "UPDATE reservations SET total_amount = @total WHERE reservation_id = @id;";
                await using (var cmd = new SqlCommand(updateResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
                    pTotal.Precision = 10;
                    pTotal.Scale = 2;
                    pTotal.Value = newTotal;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return newTotal;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<decimal> RemoveReservationServiceAsync(long reservationId, long reservationServiceId, decimal roomTotal)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                const string checkResSql = @"
                    SELECT status, total_amount, ISNULL((SELECT SUM(amount_paid) FROM payments WHERE reservation_id = r.reservation_id), 0)
                    FROM reservations r WITH (UPDLOCK, HOLDLOCK)
                    WHERE r.reservation_id = @id;";
                string status;
                decimal amountPaid;
                await using (var cmd = new SqlCommand(checkResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                        throw new InvalidOperationException("NOT_FOUND");
                    status = reader.GetString(0);
                    amountPaid = reader.GetDecimal(2);
                }

                if (status is not ("Pending" or "Confirmed" or "CheckedIn"))
                    throw new InvalidOperationException("STALE_STATUS");

                const string delSql = @"
                    DELETE FROM reservation_services
                    WHERE reservation_service_id = @rsId AND reservation_id = @resId;";
                await using (var cmd = new SqlCommand(delSql, conn, tx))
                {
                    cmd.Parameters.Add("@rsId", SqlDbType.BigInt).Value = reservationServiceId;
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    int deleted = await cmd.ExecuteNonQueryAsync();
                    if (deleted == 0)
                        throw new InvalidOperationException("SERVICE_LINE_NOT_FOUND");
                }

                const string sumSvcSql = "SELECT ISNULL(SUM(subtotal), 0) FROM reservation_services WHERE reservation_id = @resId;";
                decimal servicesTotal;
                await using (var cmd = new SqlCommand(sumSvcSql, conn, tx))
                {
                    cmd.Parameters.Add("@resId", SqlDbType.BigInt).Value = reservationId;
                    servicesTotal = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                decimal newTotal = roomTotal + servicesTotal;
                if (newTotal < amountPaid)
                    throw new InvalidOperationException($"PAYMENT_CONFLICT:{newTotal}:{amountPaid}");

                const string updateResSql = "UPDATE reservations SET total_amount = @total WHERE reservation_id = @id;";
                await using (var cmd = new SqlCommand(updateResSql, conn, tx))
                {
                    cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = reservationId;
                    var pTotal = cmd.Parameters.Add("@total", SqlDbType.Decimal);
                    pTotal.Precision = 10;
                    pTotal.Scale = 2;
                    pTotal.Value = newTotal;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return newTotal;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}
