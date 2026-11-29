using System.Data;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Helpers;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class SeasonalRateRepository : ISeasonalRateRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public SeasonalRateRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectCols = "seasonal_rate_id, room_type_id, [name], start_date, end_date, rate_multiplier, [status], status_changed_at, status_reason";

        public async Task<IReadOnlyList<SeasonalRateListItem>> GetAllAsync(long? roomTypeId, DateOnly today)
        {
            const string sql = @"
                SELECT
                    sr.seasonal_rate_id,
                    sr.room_type_id,
                    rt.[name] AS room_type_name,
                    sr.[name],
                    sr.start_date,
                    sr.end_date,
                    sr.rate_multiplier,
                    rt.base_week_day_rate,
                    rt.base_week_end_rate,
                    sr.[status],
                    sr.status_changed_at,
                    sr.status_reason
                FROM seasonal_rates sr
                INNER JOIN room_types rt ON rt.room_type_id = sr.room_type_id
                WHERE (@roomTypeId IS NULL OR sr.room_type_id = @roomTypeId)
                ORDER BY sr.start_date ASC, rt.[name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = (object?)roomTypeId ?? DBNull.Value;

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<SeasonalRateListItem>();
            while (await reader.ReadAsync())
            {
                var start = DateOnly.FromDateTime(reader.GetDateTime(4));
                var end = DateOnly.FromDateTime(reader.GetDateTime(5));
                int nights = Math.Max(1, end.DayNumber - start.DayNumber + 1);
                string dbStatus = reader.GetString(9);
                DateTime? statusChangedAt = reader.IsDBNull(10) ? null : reader.GetDateTime(10);
                string? statusReason = reader.IsDBNull(11) ? null : reader.GetString(11);
                string status = SeasonStatus.Compute(dbStatus, start, end, today);

                list.Add(new SeasonalRateListItem(
                    SeasonalRateId: reader.GetInt64(0),
                    RoomTypeId: reader.GetInt64(1),
                    RoomTypeName: reader.GetString(2),
                    Name: reader.GetString(3),
                    StartDate: start,
                    EndDate: end,
                    RateMultiplier: reader.GetDecimal(6),
                    BaseWeekDayRate: reader.GetDecimal(7),
                    BaseWeekEndRate: reader.GetDecimal(8),
                    Status: status,
                    StatusChangedAt: statusChangedAt,
                    StatusReason: statusReason,
                    Nights: nights));
            }
            return list;
        }

        public async Task<SeasonalRate?> GetByIdAsync(long id)
        {
            string sql = $"SELECT {SelectCols} FROM seasonal_rates WHERE seasonal_rate_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<IReadOnlyList<SeasonalRate>> GetActiveForRangeAsync(DateOnly from, DateOnly to)
        {
            string sql = $@"
                SELECT {SelectCols}
                FROM seasonal_rates
                WHERE [status] = 'Scheduled'
                  AND start_date <= @to AND end_date >= @from
                ORDER BY start_date ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@from", SqlDbType.Date).Value = from.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@to", SqlDbType.Date).Value = to.ToDateTime(TimeOnly.MinValue);

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<SeasonalRate>();
            while (await reader.ReadAsync())
                list.Add(Map(reader));
            return list;
        }

        public async Task<IReadOnlyList<SeasonalRate>> FindOverlapsAsync(long roomTypeId, DateOnly start, DateOnly end, long? excludeId = null)
        {
            string sql = excludeId.HasValue
                ? $@"SELECT {SelectCols}
                     FROM seasonal_rates
                     WHERE room_type_id = @roomTypeId
                       AND [status] = 'Scheduled'
                       AND start_date <= @end
                       AND end_date >= @start
                       AND seasonal_rate_id <> @excludeId;"
                : $@"SELECT {SelectCols}
                     FROM seasonal_rates
                     WHERE room_type_id = @roomTypeId
                       AND [status] = 'Scheduled'
                       AND start_date <= @end
                       AND end_date >= @start;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = roomTypeId;
            cmd.Parameters.Add("@start", SqlDbType.Date).Value = start.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@end", SqlDbType.Date).Value = end.ToDateTime(TimeOnly.MinValue);
            if (excludeId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<SeasonalRate>();
            while (await reader.ReadAsync())
                list.Add(Map(reader));
            return list;
        }

        public async Task<IReadOnlyList<long>> CreateManyAsync(IEnumerable<SeasonalRate> rates)
        {
            const string sql = @"
                INSERT INTO seasonal_rates (room_type_id, [name], start_date, end_date, rate_multiplier)
                OUTPUT INSERTED.seasonal_rate_id
                VALUES (@roomTypeId, @name, @startDate, @endDate, @multiplier);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
            try
            {
                var ids = new List<long>();
                foreach (var rate in rates)
                {
                    await using var cmd = new SqlCommand(sql, conn, tx);
                    cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = rate.RoomTypeId;
                    cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = rate.Name;
                    cmd.Parameters.Add("@startDate", SqlDbType.Date).Value = rate.StartDate.ToDateTime(TimeOnly.MinValue);
                    cmd.Parameters.Add("@endDate", SqlDbType.Date).Value = rate.EndDate.ToDateTime(TimeOnly.MinValue);

                    var pMult = cmd.Parameters.Add("@multiplier", SqlDbType.Decimal);
                    pMult.Precision = 4;
                    pMult.Scale = 2;
                    pMult.Value = rate.RateMultiplier;

                    ids.Add(Convert.ToInt64(await cmd.ExecuteScalarAsync()));
                }

                await tx.CommitAsync();
                return ids;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateAsync(SeasonalRate rate)
        {
            const string sql = @"
                UPDATE seasonal_rates
                SET room_type_id    = @roomTypeId,
                    [name]          = @name,
                    start_date      = @startDate,
                    end_date        = @endDate,
                    rate_multiplier = @multiplier
                WHERE seasonal_rate_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = rate.SeasonalRateId;
            cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = rate.RoomTypeId;
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = rate.Name;
            cmd.Parameters.Add("@startDate", SqlDbType.Date).Value = rate.StartDate.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@endDate", SqlDbType.Date).Value = rate.EndDate.ToDateTime(TimeOnly.MinValue);

            var pMult = cmd.Parameters.Add("@multiplier", SqlDbType.Decimal);
            pMult.Precision = 4;
            pMult.Scale = 2;
            pMult.Value = rate.RateMultiplier;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateStatusAsync(long id, string status, DateTime? changedAt, string? reason)
        {
            const string sql = @"
                UPDATE seasonal_rates
                SET [status]          = @status,
                    status_changed_at = @changedAt,
                    status_reason     = @reason
                WHERE seasonal_rate_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 10).Value = status;
            cmd.Parameters.Add("@changedAt", SqlDbType.DateTime2).Value = (object?)changedAt ?? DBNull.Value;
            cmd.Parameters.Add("@reason", SqlDbType.NVarChar, 255).Value = (object?)reason ?? DBNull.Value;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> DeleteAsync(long id)
        {
            const string sql = "DELETE FROM seasonal_rates WHERE seasonal_rate_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        private static SeasonalRate Map(SqlDataReader r) => new()
        {
            SeasonalRateId = r.GetInt64(0),
            RoomTypeId = r.GetInt64(1),
            Name = r.GetString(2),
            StartDate = DateOnly.FromDateTime(r.GetDateTime(3)),
            EndDate = DateOnly.FromDateTime(r.GetDateTime(4)),
            RateMultiplier = r.GetDecimal(5),
            Status = r.GetString(6),
            StatusChangedAt = r.IsDBNull(7) ? null : r.GetDateTime(7),
            StatusReason = r.IsDBNull(8) ? null : r.GetString(8)
        };
    }
}

