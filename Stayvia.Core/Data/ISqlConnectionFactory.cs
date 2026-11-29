using Microsoft.Data.SqlClient;

namespace db1.Data
{
    public interface ISqlConnectionFactory
    {
        SqlConnection Create();
        Task<SqlConnection> CreateAndOpenAsync();
    }

    public class SqlConnectionFactory : ISqlConnectionFactory
    {
        private readonly string _connectionString;

        public SqlConnectionFactory(string connectionString)
        {
            _connectionString = connectionString;
        }

        public SqlConnection Create() => new SqlConnection(_connectionString);

        public async Task<SqlConnection> CreateAndOpenAsync()
        {
            var connection = Create();
            try
            {
                await connection.OpenAsync();
                return connection;
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }
}