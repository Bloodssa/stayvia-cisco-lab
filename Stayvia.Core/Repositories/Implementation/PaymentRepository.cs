using db1.Data;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using System.Data;

namespace db1.Repositories.Implementation
{
    public class PaymentRepository : IPaymentRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public PaymentRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectCols = "payment_id, reservation_id, payment_name, payment_method, payment_date, amount_paid";

        public async Task<IReadOnlyList<PaymentListItem>> GetByReservationIdAsync(long reservationId)
        {
            const string sql = $"SELECT {SelectCols} FROM payments WHERE reservation_id = @reservationId ORDER BY payment_date ASC, payment_id ASC;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@reservationId", SqlDbType.BigInt).Value = reservationId;

            var list = new List<PaymentListItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(Map(reader));
            return list;
        }

        public async Task<decimal> GetTotalPaidAsync(long reservationId)
        {
            const string sql = "SELECT ISNULL(SUM(amount_paid), 0) FROM payments WHERE reservation_id = @reservationId;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@reservationId", SqlDbType.BigInt).Value = reservationId;

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToDecimal(result);
        }

        public async Task<decimal> SumPaidAsync(long reservationId, SqlConnection conn, SqlTransaction tx)
        {
            const string sql = "SELECT ISNULL(SUM(amount_paid), 0) FROM payments WHERE reservation_id = @reservationId;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@reservationId", SqlDbType.BigInt).Value = reservationId;

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToDecimal(result);
        }

        public Task<long> AddAsync(long reservationId, string paymentName, string paymentMethod, decimal amountPaid)
            => AddWithDateAsync(reservationId, paymentName, paymentMethod, DateTime.Now, amountPaid);

        public async Task<long> AddWithDateAsync(
            long reservationId,
            string paymentName,
            string paymentMethod,
            DateTime paymentDate,
            decimal amountPaid,
            SqlConnection? conn = null,
            SqlTransaction? tx = null)
        {
            const string sql = @"
                INSERT INTO payments (reservation_id, payment_name, payment_method, payment_date, amount_paid)
                OUTPUT INSERTED.payment_id
                VALUES (@reservationId, @paymentName, @paymentMethod, @paymentDate, @amountPaid);";

            bool ownsConn = conn is null;
            conn ??= await _factory.CreateAndOpenAsync();
            try
            {
                await using var cmd = tx is not null ? new SqlCommand(sql, conn, tx) : new SqlCommand(sql, conn);
                cmd.Parameters.Add("@reservationId", SqlDbType.BigInt).Value = reservationId;
                cmd.Parameters.Add("@paymentName", SqlDbType.NVarChar, 100).Value = paymentName.Trim();
                cmd.Parameters.Add("@paymentMethod", SqlDbType.VarChar, 12).Value = paymentMethod.Trim();
                cmd.Parameters.Add("@paymentDate", SqlDbType.DateTime2).Value = paymentDate;

                var pAmount = cmd.Parameters.Add("@amountPaid", SqlDbType.Decimal);
                pAmount.Precision = 10;
                pAmount.Scale = 2;
                pAmount.Value = amountPaid;

                return Convert.ToInt64(await cmd.ExecuteScalarAsync());
            }
            finally
            {
                if (ownsConn)
                    await conn.DisposeAsync();
            }
        }

        public async Task<bool> DeleteAsync(long paymentId)
        {
            const string sql = "DELETE FROM payments WHERE payment_id = @paymentId;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@paymentId", SqlDbType.BigInt).Value = paymentId;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<PaymentListItem?> GetByIdAsync(long paymentId)
        {
            const string sql = $"SELECT {SelectCols} FROM payments WHERE payment_id = @paymentId;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@paymentId", SqlDbType.BigInt).Value = paymentId;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return Map(reader);
            return null;
        }

        public async Task<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)> ListAsync(
            string? search,
            string? method,
            DateTime? fromDate,
            DateTime? toExclusiveDate,
            int limit = 200)
        {
            const string sql = @"
                SELECT
                    p.payment_id,
                    p.reservation_id,
                    LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) AS full_name,
                    p.payment_name,
                    p.payment_method,
                    p.payment_date,
                    p.amount_paid,
                    COUNT(1) OVER() AS total_count
                FROM payments p
                INNER JOIN reservations r ON r.reservation_id = p.reservation_id
                INNER JOIN users u ON u.user_id = r.user_id
                WHERE (@searchPattern IS NULL OR (
                       p.payment_id = @searchNumeric
                    OR r.reservation_id = @searchNumeric
                    OR LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) LIKE @searchPattern ESCAPE '\'
                    OR p.payment_name LIKE @searchPattern ESCAPE '\'
                ))
                AND (@method IS NULL OR p.payment_method = @method)
                AND (@fromDate IS NULL OR p.payment_date >= @fromDate)
                AND (@toExclusiveDate IS NULL OR p.payment_date < @toExclusiveDate)
                ORDER BY p.payment_date DESC, p.payment_id DESC
                OFFSET 0 ROWS FETCH NEXT @limit ROWS ONLY;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            string? pattern = !string.IsNullOrWhiteSpace(search) ? $"%{EscapeLike(search.Trim())}%" : null;
            long? numericId = ParseNumericId(search);

            cmd.Parameters.Add("@searchPattern", SqlDbType.NVarChar, 100).Value = (object?)pattern ?? DBNull.Value;
            cmd.Parameters.Add("@searchNumeric", SqlDbType.BigInt).Value = (object?)numericId ?? DBNull.Value;
            cmd.Parameters.Add("@method", SqlDbType.VarChar, 12).Value =
                (!string.IsNullOrWhiteSpace(method) && !method.StartsWith("All", StringComparison.OrdinalIgnoreCase))
                    ? (object)method.Trim()
                    : DBNull.Value;

            cmd.Parameters.Add("@fromDate", SqlDbType.DateTime2).Value = (object?)fromDate ?? DBNull.Value;
            cmd.Parameters.Add("@toExclusiveDate", SqlDbType.DateTime2).Value = (object?)toExclusiveDate ?? DBNull.Value;
            cmd.Parameters.Add("@limit", SqlDbType.Int).Value = limit;

            var list = new List<PaymentAdminListItem>();
            int totalCount = 0;

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new PaymentAdminListItem(
                    reader.GetInt64(0),
                    reader.GetInt64(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetDateTime(5),
                    reader.GetDecimal(6)));

                totalCount = reader.GetInt32(7);
            }

            return (list, totalCount);
        }

        public async Task<PaymentSummaryAggregate> GetSummaryAsync(
            string? search,
            DateTime? fromDate,
            DateTime? toExclusiveDate)
        {
            const string sql = @"
                SELECT
                    ISNULL(SUM(p.amount_paid), 0) AS total_amount,
                    COUNT(1) AS total_count,
                    ISNULL(SUM(CASE WHEN p.payment_method = 'Cash' THEN p.amount_paid ELSE 0 END), 0) AS cash_amount,
                    COUNT(CASE WHEN p.payment_method = 'Cash' THEN 1 END) AS cash_count,
                    ISNULL(SUM(CASE WHEN p.payment_method = 'Card' THEN p.amount_paid ELSE 0 END), 0) AS card_amount,
                    COUNT(CASE WHEN p.payment_method = 'Card' THEN 1 END) AS card_count,
                    ISNULL(SUM(CASE WHEN p.payment_method IN ('EWallet', 'BankTransfer') THEN p.amount_paid ELSE 0 END), 0) AS ewallet_bank_amount,
                    COUNT(CASE WHEN p.payment_method IN ('EWallet', 'BankTransfer') THEN 1 END) AS ewallet_bank_count
                FROM payments p
                INNER JOIN reservations r ON r.reservation_id = p.reservation_id
                INNER JOIN users u ON u.user_id = r.user_id
                WHERE (@searchPattern IS NULL OR (
                       p.payment_id = @searchNumeric
                    OR r.reservation_id = @searchNumeric
                    OR LTRIM(RTRIM(CONCAT(u.first_name, ' ', u.last_name))) LIKE @searchPattern ESCAPE '\'
                    OR p.payment_name LIKE @searchPattern ESCAPE '\'
                ))
                AND (@fromDate IS NULL OR p.payment_date >= @fromDate)
                AND (@toExclusiveDate IS NULL OR p.payment_date < @toExclusiveDate);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            string? pattern = !string.IsNullOrWhiteSpace(search) ? $"%{EscapeLike(search.Trim())}%" : null;
            long? numericId = ParseNumericId(search);

            cmd.Parameters.Add("@searchPattern", SqlDbType.NVarChar, 100).Value = (object?)pattern ?? DBNull.Value;
            cmd.Parameters.Add("@searchNumeric", SqlDbType.BigInt).Value = (object?)numericId ?? DBNull.Value;
            cmd.Parameters.Add("@fromDate", SqlDbType.DateTime2).Value = (object?)fromDate ?? DBNull.Value;
            cmd.Parameters.Add("@toExclusiveDate", SqlDbType.DateTime2).Value = (object?)toExclusiveDate ?? DBNull.Value;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new PaymentSummaryAggregate(
                    reader.GetDecimal(0),
                    reader.GetInt32(1),
                    reader.GetDecimal(2),
                    reader.GetInt32(3),
                    reader.GetDecimal(4),
                    reader.GetInt32(5),
                    reader.GetDecimal(6),
                    reader.GetInt32(7));
            }

            return new PaymentSummaryAggregate(0m, 0, 0m, 0, 0m, 0, 0m, 0);
        }

        private static string EscapeLike(string input)
        {
            return input.Replace("[", "[[]")
                        .Replace("%", "[%]")
                        .Replace("_", "[_]");
        }

        private static long? ParseNumericId(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            string trimmed = input.Trim();
            if (trimmed.StartsWith("PMT-", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);
            else if (trimmed.StartsWith("R-", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(2);
            else if (trimmed.StartsWith("RSV-", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);

            if (long.TryParse(trimmed, out long id) && id > 0)
                return id;
            return null;
        }

        private static PaymentListItem Map(SqlDataReader r) => new(
            r.GetInt64(0),
            r.GetInt64(1),
            r.GetString(2),
            r.GetString(3),
            r.GetDateTime(4),
            r.GetDecimal(5));
    }
}
