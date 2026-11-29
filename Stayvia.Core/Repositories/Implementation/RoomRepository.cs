using System.Data;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class RoomRepository : IRoomRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public RoomRepository(ISqlConnectionFactory factory) => _factory = factory;

        // Columns for the list query (JOIN with room_types + primary image subquery)
        private const string ListCols = @"
            r.room_id,
            r.room_type_id,
            rt.[name],
            r.room_number,
            r.floor_number,
            r.[status],
            rt.base_week_day_rate,
            rt.base_week_end_rate,
            rt.max_occupancy,
            (SELECT TOP 1 ri.image_path
             FROM room_images ri
             WHERE ri.room_id = r.room_id
             ORDER BY ri.is_primary DESC, ri.room_image_id ASC) AS primary_image_path";

        // Columns for the single-room query
        private const string SelectCols = "room_id, room_type_id, room_number, floor_number, [status]";

        public async Task<IReadOnlyList<RoomListItem>> GetAllAsync()
        {
            string sql = $@"
                SELECT {ListCols}
                FROM rooms r
                INNER JOIN room_types rt ON rt.room_type_id = r.room_type_id
                ORDER BY r.room_number ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            var list = new List<RoomListItem>();
            while (await reader.ReadAsync())
                list.Add(MapListItem(reader));
            return list;
        }

        public async Task<Room?> GetByIdAsync(long id)
        {
            string sql = $"SELECT {SelectCols} FROM rooms WHERE room_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? MapRoom(reader) : null;
        }

        public async Task<long> CreateAsync(Room room, List<string> imagePaths)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
            try
            {
                // Insert room
                long newRoomId;
                const string insertRoom = @"
                    INSERT INTO rooms (room_type_id, room_number, floor_number, [status])
                    OUTPUT INSERTED.room_id
                    VALUES (@roomTypeId, @roomNumber, @floorNumber, @status);";

                await using (var cmd = new SqlCommand(insertRoom, conn, tx))
                {
                    cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = room.RoomTypeId;
                    cmd.Parameters.Add("@roomNumber", SqlDbType.VarChar, 12).Value = room.RoomNumber;
                    cmd.Parameters.Add("@floorNumber", SqlDbType.SmallInt).Value = room.FloorNumber;
                    cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = room.Status;
                    newRoomId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                }

                // Insert images
                const string insertImage = @"
                    INSERT INTO room_images (room_id, image_path, is_primary)
                    VALUES (@roomId, @imagePath, @isPrimary);";

                for (int i = 0; i < imagePaths.Count; i++)
                {
                    await using var cmd = new SqlCommand(insertImage, conn, tx);
                    cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = newRoomId;
                    cmd.Parameters.Add("@imagePath", SqlDbType.NVarChar, 255).Value = imagePaths[i];
                    cmd.Parameters.Add("@isPrimary", SqlDbType.Bit).Value = (i == 0);
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return newRoomId;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateAsync(Room room)
        {
            const string sql = @"
                UPDATE rooms
                SET room_type_id = @roomTypeId,
                    room_number  = @roomNumber,
                    floor_number = @floorNumber,
                    [status]     = @status
                WHERE room_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = room.RoomId;
            cmd.Parameters.Add("@roomTypeId", SqlDbType.BigInt).Value = room.RoomTypeId;
            cmd.Parameters.Add("@roomNumber", SqlDbType.VarChar, 12).Value = room.RoomNumber;
            cmd.Parameters.Add("@floorNumber", SqlDbType.SmallInt).Value = room.FloorNumber;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 12).Value = room.Status;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> DeleteAsync(long id)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
            try
            {
                await using (var cmd1 = new SqlCommand(
                    "DELETE FROM room_images WHERE room_id = @id;", conn, tx))
                {
                    cmd1.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
                    await cmd1.ExecuteNonQueryAsync();
                }

                int affected;
                await using (var cmd2 = new SqlCommand(
                    "DELETE FROM rooms WHERE room_id = @id;", conn, tx))
                {
                    cmd2.Parameters.Add("@id", SqlDbType.BigInt).Value = id;
                    affected = await cmd2.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return affected > 0;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> RoomNumberExistsAsync(string roomNumber, long? excludeId = null)
        {
            string sql = excludeId.HasValue
                ? "SELECT COUNT(1) FROM rooms WHERE room_number = @roomNumber AND room_id <> @excludeId;"
                : "SELECT COUNT(1) FROM rooms WHERE room_number = @roomNumber;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomNumber", SqlDbType.VarChar, 12).Value = roomNumber;
            if (excludeId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        // --- Mappers ---

        private static RoomListItem MapListItem(SqlDataReader r) => new(
            RoomId:           r.GetInt64(0),
            RoomTypeId:       r.GetInt64(1),
            RoomTypeName:     r.GetString(2),
            RoomNumber:       r.GetString(3),
            FloorNumber:      r.GetInt16(4),
            Status:           r.GetString(5),
            BaseWeekDayRate:  r.GetDecimal(6),
            BaseWeekEndRate:  r.GetDecimal(7),
            MaxOccupancy:     r.GetByte(8),
            PrimaryImagePath: r.IsDBNull(9) ? null : r.GetString(9)
        );

        private static Room MapRoom(SqlDataReader r) => new()
        {
            RoomId      = r.GetInt64(0),
            RoomTypeId  = r.GetInt64(1),
            RoomNumber  = r.GetString(2),
            FloorNumber = r.GetInt16(3),
            Status      = r.GetString(4)
        };
    }
}

