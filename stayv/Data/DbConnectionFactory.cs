using Microsoft.Data.SqlClient;

namespace stayv.Data;

public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("Default")!;
    }

    public SqlConnection Create() => new(_connectionString);
}