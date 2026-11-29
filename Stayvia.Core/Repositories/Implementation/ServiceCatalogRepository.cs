using db1.Data;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using System.Data;

namespace db1.Repositories.Implementation
{
    public class ServiceCatalogRepository : IServiceCatalogRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public ServiceCatalogRepository(ISqlConnectionFactory factory) => _factory = factory;

        public async Task<IReadOnlyList<ServiceCatalogItem>> ListCatalogAsync()
        {
            const string sql = "SELECT service_id, name, price FROM services ORDER BY name ASC;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            var list = new List<ServiceCatalogItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ServiceCatalogItem(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetDecimal(2)));
            }
            return list;
        }

        public async Task<IReadOnlyList<ServiceAdminListItem>> ListAdminAsync(string? search)
        {
            const string sql = @"
SELECT
    s.service_id,
    s.name,
    s.price,
    COUNT(rs.reservation_service_id) AS times_used,
    ISNULL(SUM(rs.subtotal), 0) AS total_revenue
FROM services s
LEFT JOIN reservation_services rs ON rs.service_id = s.service_id
WHERE (@searchPattern IS NULL OR s.name LIKE @searchPattern ESCAPE '\')
GROUP BY s.service_id, s.name, s.price
ORDER BY s.name ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            string? pattern = !string.IsNullOrWhiteSpace(search) ? $"%{EscapeLike(search.Trim())}%" : null;
            cmd.Parameters.Add("@searchPattern", SqlDbType.NVarChar, 80).Value = (object?)pattern ?? DBNull.Value;

            var list = new List<ServiceAdminListItem>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ServiceAdminListItem(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetDecimal(2),
                    reader.GetInt32(3),
                    reader.GetDecimal(4)));
            }
            return list;
        }

        public async Task<ServiceCatalogItem?> GetByIdAsync(long serviceId)
        {
            const string sql = "SELECT service_id, name, price FROM services WHERE service_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = serviceId;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new ServiceCatalogItem(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetDecimal(2));
            }
            return null;
        }

        public async Task<bool> NameExistsAsync(string name, long? excludeId = null)
        {
            const string sql = @"
SELECT COUNT(1)
FROM services
WHERE LOWER(name) = LOWER(@name)
  AND (@excludeId IS NULL OR service_id != @excludeId);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name.Trim();
            cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = (object?)excludeId ?? DBNull.Value;

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result) > 0;
        }

        public async Task<long> CreateAsync(string name, decimal price)
        {
            const string sql = @"
INSERT INTO services (name, price)
OUTPUT INSERTED.service_id
VALUES (@name, @price);";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name.Trim();

            var pPrice = cmd.Parameters.Add("@price", SqlDbType.Decimal);
            pPrice.Precision = 10;
            pPrice.Scale = 2;
            pPrice.Value = price;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<bool> UpdateAsync(long serviceId, string name, decimal price)
        {
            const string sql = @"
UPDATE services
SET name = @name, price = @price
WHERE service_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = serviceId;
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 80).Value = name.Trim();

            var pPrice = cmd.Parameters.Add("@price", SqlDbType.Decimal);
            pPrice.Precision = 10;
            pPrice.Scale = 2;
            pPrice.Value = price;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<int> GetUsageCountAsync(long serviceId)
        {
            const string sql = "SELECT COUNT(1) FROM reservation_services WHERE service_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = serviceId;

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        public async Task<bool> DeleteAsync(long serviceId)
        {
            const string sql = "DELETE FROM services WHERE service_id = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = serviceId;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        private static string EscapeLike(string input)
        {
            return input.Replace("[", "[[]")
                        .Replace("%", "[%]")
                        .Replace("_", "[_]");
        }
    }
}

