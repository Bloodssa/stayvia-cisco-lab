using System.Data;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class HotelServiceRepository : IHotelServiceRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public HotelServiceRepository(ISqlConnectionFactory factory) => _factory = factory;

        private const string SelectCols = "service_id, [name], price";

        public async Task<IReadOnlyList<ServiceListItem>> GetAllAsync()
        {
            const string sql = @"
                SELECT
                    s.service_id,
                    s.[name],
                    s.price,
                    (SELECT COUNT(*) FROM reservation_services rs WHERE rs.service_id = s.service_id) AS usage_count
                FROM services s
                ORDER BY s.[name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            var list = new List<ServiceListItem>();
            while (await reader.ReadAsync())
            {
                list.Add(new ServiceListItem(
                    ServiceId: reader.GetInt64(0),
                    Name: reader.GetString(1),
                    Price: reader.GetDecimal(2),
                    UsageCount: reader.GetInt32(3)));
            }
            return list;
        }

        public async Task<Service?> GetByIdAsync(long id)
        {
            string sql = $"SELECT {SelectCols} FROM services WHERE service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<bool> NameExistsAsync(string name, long? excludeId = null)
        {
            string sql = excludeId.HasValue
                ? "SELECT COUNT(1) FROM services WHERE LOWER([name]) = LOWER(@name) AND service_id <> @excludeId;"
                : "SELECT COUNT(1) FROM services WHERE LOWER([name]) = LOWER(@name);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name;
            if (excludeId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        public async Task<int> CountUsageAsync(long id)
        {
            const string sql = "SELECT COUNT(*) FROM reservation_services WHERE service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<long> CreateAsync(Service service)
        {
            const string sql = @"
                INSERT INTO services ([name], price)
                OUTPUT INSERTED.service_id
                VALUES (@name, @price);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = service.Name;

            var pPrice = cmd.Parameters.Add("@price", SqlDbType.Decimal);
            pPrice.Precision = 10;
            pPrice.Scale = 2;
            pPrice.Value = service.Price;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> UpdateAsync(Service service)
        {
            const string sql = @"
                UPDATE services
                SET [name] = @name,
                    price  = @price
                WHERE service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = service.ServiceId;
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = service.Name;

            var pPrice = cmd.Parameters.Add("@price", SqlDbType.Decimal);
            pPrice.Precision = 10;
            pPrice.Scale = 2;
            pPrice.Value = service.Price;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> DeleteAsync(long id)
        {
            const string sql = "DELETE FROM services WHERE service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = id;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        private static Service Map(SqlDataReader r) => new()
        {
            ServiceId = r.GetInt64(0),
            Name = r.GetString(1),
            Price = r.GetDecimal(2)
        };
    }
}

