using System.Data;
using System.Text;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class StayRepository : IStayRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public StayRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectRowCols = @"
            res.reservation_id,
            res.user_id,
            LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) AS full_name,
            u.email,
            u.contact_number,
            res.room_id,
            rm.room_number,
            rm.room_type_id,
            rt.[name] AS room_type_name,
            res.check_in_date,
            res.check_out_date,
            res.[status],
            res.date_booked,
            res.total_amount,
            ISNULL((SELECT SUM(rs.subtotal) FROM reservation_services rs WHERE rs.reservation_id = res.reservation_id AND rs.[status] = 'Approved'), 0) AS approved_addons,
            ISNULL((SELECT SUM(p.amount_paid) FROM payments p WHERE p.reservation_id = res.reservation_id), 0) AS amount_paid,
            res.num_guests,
            res.notes,
            rm.[status] AS room_status";

        private const string FromJoin = @"
            FROM reservations res
            INNER JOIN users u ON u.user_id = res.user_id
            INNER JOIN rooms rm ON rm.room_id = res.room_id
            INNER JOIN room_types rt ON rt.room_type_id = rm.room_type_id";

        public async Task<PagedResult<ReservationRowDto>> SearchAsync(ReservationQuery query)
        {
            int page = Math.Max(1, query.Page);
            int pageSize = Math.Clamp(query.PageSize, 1, 100);
            int offset = (page - 1) * pageSize;

            var where = new StringBuilder(" WHERE 1 = 1");
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var countCmd = new SqlCommand { Connection = conn };
            await using var dataCmd = new SqlCommand { Connection = conn };

            void AddParam(string name, SqlDbType type, object value, int size = 0)
            {
                if (size > 0)
                {
                    countCmd.Parameters.Add(name, type, size).Value = value;
                    dataCmd.Parameters.Add(name, type, size).Value = value;
                }
                else
                {
                    countCmd.Parameters.Add(name, type).Value = value;
                    dataCmd.Parameters.Add(name, type).Value = value;
                }
            }

            if (!string.IsNullOrWhiteSpace(query.Status) && !string.Equals(query.Status, "All", StringComparison.OrdinalIgnoreCase))
            {
                where.Append(" AND res.[status] = @status");
                AddParam("@status", SqlDbType.VarChar, query.Status.Trim(), 12);
            }

            if (query.From.HasValue)
            {
                where.Append(" AND res.check_in_date >= @fromDate");
                AddParam("@fromDate", SqlDbType.Date, query.From.Value.ToDateTime(TimeOnly.MinValue));
            }

            if (query.To.HasValue)
            {
                where.Append(" AND res.check_in_date <= @toDate");
                AddParam("@toDate", SqlDbType.Date, query.To.Value.ToDateTime(TimeOnly.MinValue));
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                where.Append(@" AND (
                    CAST(res.reservation_id AS VARCHAR(20)) LIKE @q
                    OR LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) LIKE @q
                    OR u.email LIKE @q
                    OR rm.room_number LIKE @q
                )");
                AddParam("@q", SqlDbType.NVarChar, $"%{query.Search.Trim()}%", 120);
            }

            countCmd.CommandText = $"SELECT COUNT(1) {FromJoin} {where};";
            int totalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());

            string orderBy = query.Sort switch
            {
                "checkin-asc" => "res.check_in_date ASC, res.reservation_id DESC",
                "checkin-desc" => "res.check_in_date DESC, res.reservation_id DESC",
                _ => "res.reservation_id DESC"
            };

            dataCmd.CommandText = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                {where}
                ORDER BY {orderBy}
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            dataCmd.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
            dataCmd.Parameters.Add("@pageSize", SqlDbType.Int).Value = pageSize;

            var items = new List<ReservationRowDto>();
            await using var reader = await dataCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                items.Add(MapRow(reader));

            return new PagedResult<ReservationRowDto>(items, totalCount, page, pageSize);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetByUserAsync(long userId, string? status = null)
        {
            var sql = new StringBuilder($"SELECT {SelectRowCols} {FromJoin} WHERE res.user_id = @userId");
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand { Connection = conn };
            cmd.Parameters.Add("@userId", SqlDbType.BigInt).Value = userId;

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                sql.Append(" AND res.[status] = @status");
                cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = status.Trim();
            }

            sql.Append(" ORDER BY res.reservation_id DESC;");
            cmd.CommandText = sql.ToString();

            var list = new List<ReservationRowDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
            return list;
        }

        public async Task<ReservationRowDto?> GetDetailsAsync(long id)
        {
            string sql = $"SELECT {SelectRowCols} {FromJoin} WHERE res.reservation_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? MapRow(reader) : null;
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetArrivalsAsync(DateOnly from, DateOnly to)
        {
            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.[status] <> 'Cancelled'
                  AND res.check_in_date >= @from AND res.check_in_date <= @to
                ORDER BY res.check_in_date ASC, res.reservation_id ASC;";

            return await QueryRangeAsync(sql, from, to);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetDeparturesAsync(DateOnly from, DateOnly to)
        {
            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.[status] <> 'Cancelled'
                  AND res.check_out_date >= @from AND res.check_out_date <= @to
                ORDER BY res.check_out_date ASC, res.reservation_id ASC;";

            return await QueryRangeAsync(sql, from, to);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetArrivalsAsync(DateOnly date, bool includeCompleted)
        {
            string statusFilter = includeCompleted
                ? "res.[status] IN ('Confirmed', 'CheckedIn')"
                : "res.[status] = 'Confirmed'";

            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.check_in_date = @targetDate
                  AND {statusFilter}
                ORDER BY CASE WHEN res.[status] = 'Confirmed' THEN 0 ELSE 1 END, rm.room_number ASC, res.reservation_id ASC;";

            return await QueryDateAsync(sql, date);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetDeparturesAsync(DateOnly date, bool includeCompleted)
        {
            string statusFilter = includeCompleted
                ? "res.[status] IN ('CheckedIn', 'CheckedOut')"
                : "res.[status] = 'CheckedIn'";

            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.check_out_date = @targetDate
                  AND {statusFilter}
                ORDER BY CASE WHEN res.[status] = 'CheckedIn' THEN 0 ELSE 1 END, rm.room_number ASC, res.reservation_id ASC;";

            return await QueryDateAsync(sql, date);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetOverdueArrivalsAsync(DateOnly today)
        {
            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.[status] = 'Confirmed'
                  AND res.check_in_date < @targetDate
                ORDER BY res.check_in_date ASC, res.reservation_id ASC;";

            return await QueryDateAsync(sql, today);
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetOverdueDeparturesAsync(DateOnly today)
        {
            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.[status] = 'CheckedIn'
                  AND res.check_out_date < @targetDate
                ORDER BY res.check_out_date ASC, res.reservation_id ASC;";

            return await QueryDateAsync(sql, today);
        }

        public async Task<int> CountPendingArrivalsAsync(DateOnly date)
        {
            const string sql = @"
                SELECT COUNT(1)
                FROM reservations
                WHERE [status] = 'Pending'
                  AND check_in_date = @targetDate;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@targetDate", SqlDbType.Date).Value = date.ToDateTime(TimeOnly.MinValue);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        private async Task<IReadOnlyList<ReservationRowDto>> QueryDateAsync(string sql, DateOnly date)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@targetDate", SqlDbType.Date).Value = date.ToDateTime(TimeOnly.MinValue);

            var list = new List<ReservationRowDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
            return list;
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetOccupiedOnDateAsync(DateOnly date)
        {
            string sql = $@"
                SELECT {SelectRowCols}
                {FromJoin}
                WHERE res.[status] <> 'Cancelled'
                  AND res.check_in_date <= @targetDate
                  AND res.check_out_date > @targetDate;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@targetDate", SqlDbType.Date).Value = date.ToDateTime(TimeOnly.MinValue);

            var list = new List<ReservationRowDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
            return list;
        }

        public async Task<IReadOnlyList<ReservationRowDto>> GetRecentAsync(int count)
        {
            string sql = $@"
                SELECT TOP (@count) {SelectRowCols}
                {FromJoin}
                ORDER BY res.date_booked DESC, res.reservation_id DESC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@count", SqlDbType.Int).Value = Math.Clamp(count, 1, 50);

            var list = new List<ReservationRowDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
            return list;
        }

        public async Task<IReadOnlyDictionary<string, int>> GetStatusCountsAsync()
        {
            const string sql = "SELECT [status], COUNT(1) FROM reservations GROUP BY [status];";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                dict[reader.GetString(0)] = reader.GetInt32(1);
            return dict;
        }

        public async Task<IReadOnlyList<long>> GetUnavailableRoomIdsAsync(DateOnly checkIn, DateOnly checkOut, long? excludeReservationId = null)
        {
            string sql = excludeReservationId.HasValue
                ? @"SELECT DISTINCT room_id FROM reservations
                    WHERE [status] IN ('Pending', 'Confirmed', 'CheckedIn')
                      AND check_in_date < @checkOut
                      AND check_out_date > @checkIn
                      AND reservation_id <> @excludeId;"
                : @"SELECT DISTINCT room_id FROM reservations
                    WHERE [status] IN ('Pending', 'Confirmed', 'CheckedIn')
                      AND check_in_date < @checkOut
                      AND check_out_date > @checkIn;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.ToDateTime(TimeOnly.MinValue);
            if (excludeReservationId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeReservationId.Value;

            var ids = new List<long>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                ids.Add(reader.GetInt64(0));
            return ids;
        }

        public async Task<bool> HasOverlapAsync(long roomId, DateOnly checkIn, DateOnly checkOut, long? excludeId, SqlConnection conn, SqlTransaction tx)
        {
            string sql = excludeId.HasValue
                ? @"SELECT COUNT(1)
                    FROM reservations WITH (UPDLOCK, HOLDLOCK)
                    WHERE room_id = @roomId
                      AND [status] IN ('Pending', 'Confirmed', 'CheckedIn')
                      AND check_in_date < @checkOut
                      AND check_out_date > @checkIn
                      AND reservation_id <> @excludeId;"
                : @"SELECT COUNT(1)
                    FROM reservations WITH (UPDLOCK, HOLDLOCK)
                    WHERE room_id = @roomId
                      AND [status] IN ('Pending', 'Confirmed', 'CheckedIn')
                      AND check_in_date < @checkOut
                      AND check_out_date > @checkIn;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.ToDateTime(TimeOnly.MinValue);
            if (excludeId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        public async Task<long> CreateAsync(Reservation reservation, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = @"
                INSERT INTO reservations (user_id, room_id, check_in_date, check_out_date, [status], date_booked, total_amount, num_guests, notes)
                OUTPUT INSERTED.reservation_id
                VALUES (@userId, @roomId, @checkIn, @checkOut, @status, @dateBooked, @totalAmount, @numGuests, @notes);";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@userId", SqlDbType.BigInt).Value = reservation.UserId;
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = reservation.RoomId;
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = reservation.CheckInDate.Date;
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = reservation.CheckOutDate.Date;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = reservation.Status;
            cmd.Parameters.Add("@dateBooked", SqlDbType.DateTime2).Value = reservation.DateBooked;

            var pTotal = cmd.Parameters.Add("@totalAmount", SqlDbType.Decimal);
            pTotal.Precision = 10;
            pTotal.Scale = 2;
            pTotal.Value = reservation.TotalAmount;

            cmd.Parameters.Add("@numGuests", SqlDbType.TinyInt).Value = Convert.ToByte(reservation.NumGuests);
            cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = (object?)reservation.Notes ?? DBNull.Value;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> UpdateStayAsync(long id, long roomId, DateOnly checkIn, DateOnly checkOut, int numGuests, decimal totalAmount, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = @"
                UPDATE reservations
                SET room_id        = @roomId,
                    check_in_date  = @checkIn,
                    check_out_date = @checkOut,
                    num_guests     = @numGuests,
                    total_amount   = @totalAmount
                WHERE reservation_id = @id;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            cmd.Parameters.Add("@checkIn", SqlDbType.Date).Value = checkIn.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@checkOut", SqlDbType.Date).Value = checkOut.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@numGuests", SqlDbType.TinyInt).Value = Convert.ToByte(numGuests);

            var pTotal = cmd.Parameters.Add("@totalAmount", SqlDbType.Decimal);
            pTotal.Precision = 10;
            pTotal.Scale = 2;
            pTotal.Value = totalAmount;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateStatusAsync(long id, string status, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = "UPDATE reservations SET [status] = @status WHERE reservation_id = @id;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = status;
            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateRoomStatusAsync(long roomId, string status, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = "UPDATE rooms SET [status] = @status WHERE room_id = @roomId;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = status;
            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<DashboardStatsDto> GetDashboardStatsAsync(DateOnly today, DateOnly monthStart, DateOnly nextMonthStart)
        {
            const string sql = @"
                SELECT
                    (SELECT COUNT(1) FROM rooms) AS total_rooms,
                    (SELECT COUNT(1) FROM rooms WHERE [status] = 'Vacant') AS vacant_rooms,
                    (SELECT COUNT(1) FROM rooms WHERE [status] = 'Occupied') AS occupied_rooms,
                    (SELECT COUNT(1) FROM rooms WHERE [status] = 'Maintenance') AS maintenance_rooms,
                    (SELECT COUNT(1) FROM reservations WHERE check_in_date = @today AND [status] <> 'Cancelled') AS arrivals_today,
                    (SELECT COUNT(1) FROM reservations WHERE check_out_date = @today AND [status] <> 'Cancelled') AS departures_today,
                    (SELECT COUNT(1) FROM reservations WHERE [status] = 'CheckedIn') AS in_house,
                    (SELECT COUNT(1) FROM reservation_services WHERE [status] = 'Pending') AS pending_requests,
                    (SELECT COUNT(1) FROM reservations WHERE [status] <> 'Cancelled' AND date_booked >= @monthStart AND date_booked < @nextMonthStart) AS month_res,
                    ISNULL((SELECT SUM(amount_paid) FROM payments WHERE payment_date >= @monthStart AND payment_date < @nextMonthStart), 0) AS month_rev,
                    ISNULL((
                        SELECT SUM(
                            CASE WHEN (r.total_amount + ISNULL(svc.addons, 0) - ISNULL(pay.paid, 0)) > 0
                                 THEN (r.total_amount + ISNULL(svc.addons, 0) - ISNULL(pay.paid, 0))
                                 ELSE 0 END)
                        FROM reservations r
                        OUTER APPLY (SELECT SUM(subtotal) AS addons FROM reservation_services rs WHERE rs.reservation_id = r.reservation_id AND rs.[status] = 'Approved') svc
                        OUTER APPLY (SELECT SUM(amount_paid) AS paid FROM payments p WHERE p.reservation_id = r.reservation_id) pay
                        WHERE r.[status] IN ('Pending', 'Confirmed', 'CheckedIn')
                    ), 0) AS outstanding;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@today", SqlDbType.Date).Value = today.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@monthStart", SqlDbType.DateTime2).Value = monthStart.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@nextMonthStart", SqlDbType.DateTime2).Value = nextMonthStart.ToDateTime(TimeOnly.MinValue);

            await using var reader = await cmd.ExecuteReaderAsync();
            await reader.ReadAsync();
            return new DashboardStatsDto(
                TotalRooms: reader.GetInt32(0),
                VacantRooms: reader.GetInt32(1),
                OccupiedRooms: reader.GetInt32(2),
                MaintenanceRooms: reader.GetInt32(3),
                ArrivalsToday: reader.GetInt32(4),
                DeparturesToday: reader.GetInt32(5),
                InHouseCount: reader.GetInt32(6),
                PendingRequestsCount: reader.GetInt32(7),
                MonthReservationsCount: reader.GetInt32(8),
                MonthRevenue: reader.GetDecimal(9),
                OutstandingBalances: reader.GetDecimal(10));
        }

        public async Task<IReadOnlyList<RoomTypeRevenueItem>> GetRevenueByRoomTypeAsync(DateOnly? from, DateOnly? to)
        {
            const string sql = @"
                SELECT
                    rt.[name],
                    COUNT(r.reservation_id) AS bookings,
                    ISNULL(SUM(DATEDIFF(DAY, r.check_in_date, r.check_out_date)), 0) AS nights,
                    ISNULL(SUM(r.total_amount + ISNULL(svc.addons, 0)), 0) AS revenue
                FROM room_types rt
                LEFT JOIN rooms rm ON rm.room_type_id = rt.room_type_id
                LEFT JOIN reservations r ON r.room_id = rm.room_id
                    AND r.[status] <> 'Cancelled'
                    AND (@fromDate IS NULL OR r.check_in_date >= @fromDate)
                    AND (@toDate IS NULL OR r.check_in_date <= @toDate)
                OUTER APPLY (
                    SELECT SUM(rs.subtotal) AS addons
                    FROM reservation_services rs
                    WHERE rs.reservation_id = r.reservation_id AND rs.[status] = 'Approved'
                ) svc
                GROUP BY rt.room_type_id, rt.[name]
                ORDER BY revenue DESC, rt.[name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@fromDate", SqlDbType.Date).Value = from.HasValue ? from.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
            cmd.Parameters.Add("@toDate", SqlDbType.Date).Value = to.HasValue ? to.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;

            var list = new List<RoomTypeRevenueItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new RoomTypeRevenueItem(
                    RoomTypeName: reader.GetString(0),
                    Bookings: reader.GetInt32(1),
                    Nights: reader.GetInt32(2),
                    Revenue: reader.GetDecimal(3)));
            }
            return list;
        }

        private async Task<IReadOnlyList<ReservationRowDto>> QueryRangeAsync(string sql, DateOnly from, DateOnly to)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@from", SqlDbType.Date).Value = from.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@to", SqlDbType.Date).Value = to.ToDateTime(TimeOnly.MinValue);

            var list = new List<ReservationRowDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
            return list;
        }

        private static ReservationRowDto MapRow(SqlDataReader r)
        {
            var checkIn = DateOnly.FromDateTime(r.GetDateTime(9));
            var checkOut = DateOnly.FromDateTime(r.GetDateTime(10));
            int nights = Math.Max(1, checkOut.DayNumber - checkIn.DayNumber);

            return new ReservationRowDto(
                ReservationId: r.GetInt64(0),
                UserId: r.GetInt64(1),
                GuestName: r.GetString(2),
                GuestEmail: r.GetString(3),
                GuestContact: r.GetString(4),
                RoomId: r.GetInt64(5),
                RoomNumber: r.GetString(6),
                RoomTypeId: r.GetInt64(7),
                RoomTypeName: r.GetString(8),
                CheckInDate: checkIn,
                CheckOutDate: checkOut,
                Nights: nights,
                Status: r.GetString(11),
                DateBooked: r.GetDateTime(12),
                RoomCharges: r.GetDecimal(13),
                ApprovedAddOns: r.GetDecimal(14),
                AmountPaid: r.GetDecimal(15),
                NumGuests: r.GetByte(16),
                Notes: r.IsDBNull(17) ? null : r.GetString(17),
                RoomStatus: r.GetString(18));
        }
    }
}

