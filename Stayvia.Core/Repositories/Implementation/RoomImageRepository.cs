using System.Data;
using db1.Data;
using db1.Entities;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class RoomImageRepository : IRoomImageRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public RoomImageRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectCols = "room_image_id, room_id, image_path, is_primary";

        public async Task<IReadOnlyList<RoomImage>> GetByRoomIdAsync(long roomId)
        {
            const string sql = "SELECT room_image_id, room_id, image_path, is_primary FROM room_images WHERE room_id = @roomId ORDER BY is_primary DESC, room_image_id ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<RoomImage>();
            while (await reader.ReadAsync())
                list.Add(Map(reader));

            // If no image is flagged primary but images exist, treat the oldest as primary and fix the data on read
            if (list.Count > 0 && !list.Any(x => x.IsPrimary))
            {
                await reader.CloseAsync();
                list[0].IsPrimary = true;
                await using var fixCmd = new SqlCommand(
                    "UPDATE room_images SET is_primary = 1 WHERE room_image_id = @imageId;", conn);
                fixCmd.Parameters.Add("@imageId", SqlDbType.BigInt).Value = list[0].RoomImageId;
                await fixCmd.ExecuteNonQueryAsync();
            }

            return list;
        }

        public async Task<RoomImage?> GetByIdAsync(long imageId)
        {
            string sql = $"SELECT {SelectCols} FROM room_images WHERE room_image_id = @imageId;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@imageId", SqlDbType.BigInt).Value = imageId;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<int> CountByRoomAsync(long roomId)
        {
            const string sql = "SELECT COUNT(*) FROM room_images WHERE room_id = @roomId;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<long> AddAsync(long roomId, string imagePath, bool isPrimary)
        {
            const string sql = @"
                INSERT INTO room_images (room_id, image_path, is_primary)
                OUTPUT INSERTED.room_image_id
                VALUES (@roomId, @imagePath, @isPrimary);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            cmd.Parameters.Add("@imagePath", SqlDbType.NVarChar, 255).Value = imagePath;
            cmd.Parameters.Add("@isPrimary", SqlDbType.Bit).Value = isPrimary;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<string> DeleteAsync(long imageId)
        {
            const string sql = @"
                DELETE FROM room_images
                OUTPUT DELETED.image_path
                WHERE room_image_id = @imageId;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@imageId", SqlDbType.BigInt).Value = imageId;

            var result = await cmd.ExecuteScalarAsync();
            return result is DBNull || result is null ? string.Empty : (string)result;
        }

        public async Task SetPrimaryAsync(long roomId, long imageId)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
            try
            {
                await using (var cmd1 = new SqlCommand(
                    "UPDATE room_images SET is_primary = 0 WHERE room_id = @roomId;", conn, tx))
                {
                    cmd1.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
                    await cmd1.ExecuteNonQueryAsync();
                }

                await using (var cmd2 = new SqlCommand(
                    "UPDATE room_images SET is_primary = 1 WHERE room_image_id = @imageId;", conn, tx))
                {
                    cmd2.Parameters.Add("@imageId", SqlDbType.BigInt).Value = imageId;
                    await cmd2.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task PromoteOldestAsync(long roomId)
        {
            const string sql = @"
                UPDATE ri
                SET ri.is_primary = 1
                FROM room_images ri
                INNER JOIN (
                    SELECT TOP 1 room_image_id FROM room_images
                    WHERE room_id = @roomId
                    ORDER BY room_image_id ASC
                ) oldest ON ri.room_image_id = oldest.room_image_id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@roomId", SqlDbType.BigInt).Value = roomId;
            await cmd.ExecuteNonQueryAsync();
        }

        private static RoomImage Map(SqlDataReader r) => new()
        {
            RoomImageId = r.GetInt64(0),
            RoomId      = r.GetInt64(1),
            ImagePath   = r.GetString(2),
            IsPrimary   = r.GetBoolean(3)
        };
    }
}

