using System.Data;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class RoomTypeRepository : IRoomTypeRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public RoomTypeRepository(ISqlConnectionFactory factory)
            => _factory = factory;

        private const string SelectCols = "room_type_id, [name], base_week_day_rate, base_week_end_rate, max_occupancy, [description]";

        public async Task<IReadOnlyList<RoomType>> GetAllAsync()
        {
            string sql = $"SELECT {SelectCols} FROM room_types ORDER BY [name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            var list = new List<RoomType>();
            while (await reader.ReadAsync())
            {
                list.Add(Map(reader));
            }

            return list;
        }

        public async Task<IReadOnlyList<RoomTypeListItem>> GetAllWithCountsAsync()
        {
            const string sql = @"
                SELECT
                    rt.room_type_id,
                    rt.[name],
                    rt.base_week_day_rate,
                    rt.base_week_end_rate,
                    rt.max_occupancy,
                    (SELECT COUNT(*) FROM rooms r WHERE r.room_type_id = rt.room_type_id) AS room_count,
                    (SELECT COUNT(*) FROM seasonal_rates s WHERE s.room_type_id = rt.room_type_id) AS seasonal_rate_count,
                    rt.[description]
                FROM room_types rt
                ORDER BY rt.[name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            var list = new List<RoomTypeListItem>();
            while (await reader.ReadAsync())
            {
                list.Add(new RoomTypeListItem(
                    RoomTypeId: reader.GetInt64(0),
                    Name: reader.GetString(1),
                    BaseWeekDayRate: reader.GetDecimal(2),
                    BaseWeekEndRate: reader.GetDecimal(3),
                    MaxOccupancy: reader.GetByte(4),
                    RoomCount: reader.GetInt32(5),
                    SeasonalRateCount: reader.GetInt32(6),
                    RoomTypeDescription: reader.IsDBNull(7) ? null : reader.GetString(7)));
            }

            return list;
        }

        public async Task<RoomType?> GetByIdAsync(long id)
        {
            string sql = $"SELECT {SelectCols} FROM room_types WHERE room_type_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<bool> NameExistsAsync(string name, long? excludeId = null)
        {
            string sql = excludeId.HasValue
                ? "SELECT COUNT(1) FROM room_types WHERE LOWER([name]) = LOWER(@name) AND room_type_id <> @excludeId;"
                : "SELECT COUNT(1) FROM room_types WHERE LOWER([name]) = LOWER(@name);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 60).Value = name;

            if (excludeId.HasValue)
            {
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;
            }

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        public async Task<int> CountRoomsAsync(long roomTypeId)
        {
            const string sql = "SELECT COUNT(*) FROM rooms WHERE room_type_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = roomTypeId;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<int> CountSeasonalRatesAsync(long roomTypeId)
        {
            const string sql = "SELECT COUNT(*) FROM seasonal_rates WHERE room_type_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = roomTypeId;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<long> CreateAsync(RoomType roomType)
        {
            const string sql = @"
                INSERT INTO room_types ([name], base_week_day_rate, base_week_end_rate, max_occupancy, [description])
                OUTPUT INSERTED.room_type_id
                VALUES (@name, @baseWeekDayRate, @baseWeekEndRate, @maxOccupancy, @description);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 60).Value = roomType.Name;

            var pWeekday = cmd.Parameters.Add("@baseWeekDayRate", SqlDbType.Decimal);
            pWeekday.Precision = 10;
            pWeekday.Scale = 2;
            pWeekday.Value = roomType.BaseWeekDayRate;

            var pWeekend = cmd.Parameters.Add("@baseWeekEndRate", SqlDbType.Decimal);
            pWeekend.Precision = 10;
            pWeekend.Scale = 2;
            pWeekend.Value = roomType.BaseWeekEndRate;

            cmd.Parameters.Add("@maxOccupancy", SqlDbType.TinyInt).Value = Convert.ToByte(roomType.MaxOccupancy);
            cmd.Parameters.Add("@description", SqlDbType.NVarChar, 1000).Value =
                string.IsNullOrWhiteSpace(roomType.Description) ? DBNull.Value : roomType.Description;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> UpdateAsync(RoomType roomType)
        {
            const string sql = @"
                UPDATE room_types
                SET [name] = @name,
                    base_week_day_rate = @baseWeekDayRate,
                    base_week_end_rate = @baseWeekEndRate,
                    max_occupancy = @maxOccupancy,
                    [description] = @description
                WHERE room_type_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = roomType.RoomTypeId;
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 60).Value = roomType.Name;

            var pWeekday = cmd.Parameters.Add("@baseWeekDayRate", SqlDbType.Decimal);
            pWeekday.Precision = 10;
            pWeekday.Scale = 2;
            pWeekday.Value = roomType.BaseWeekDayRate;

            var pWeekend = cmd.Parameters.Add("@baseWeekEndRate", SqlDbType.Decimal);
            pWeekend.Precision = 10;
            pWeekend.Scale = 2;
            pWeekend.Value = roomType.BaseWeekEndRate;

            cmd.Parameters.Add("@maxOccupancy", SqlDbType.TinyInt).Value = Convert.ToByte(roomType.MaxOccupancy);
            cmd.Parameters.Add("@description", SqlDbType.NVarChar, 1000).Value =
                string.IsNullOrWhiteSpace(roomType.Description) ? DBNull.Value : roomType.Description;

            int affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> DeleteAsync(long id)
        {
            const string sql = "DELETE FROM room_types WHERE room_type_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            int affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static RoomType Map(SqlDataReader r) => new()
        {
            RoomTypeId = r.GetInt64(0),
            Name = r.GetString(1),
            BaseWeekDayRate = r.GetDecimal(2),
            BaseWeekEndRate = r.GetDecimal(3),
            MaxOccupancy = r.GetByte(4),
            Description = r.IsDBNull(5) ? null : r.GetString(5)
        };
    }
}
