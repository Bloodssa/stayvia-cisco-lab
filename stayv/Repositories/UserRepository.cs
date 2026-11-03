using Dapper;
using stayv.Data;
using stayv.Models;
    
namespace stayv.Repositories
{
    public class UserRepository
    {
        private const string Columns =
            "user_id, full_name, username, email, google_id, [password], [role], contact_number, [address]";

        private readonly DbConnectionFactory _db;

        public UserRepository(DbConnectionFactory db) => _db = db;

        public async Task<User?> FindByLoginAsync(string login)
        {
            using var conn = _db.Create();
            return await conn.QuerySingleOrDefaultAsync<User>(
                $"SELECT {Columns} FROM users WHERE email = @login OR username = @login",
                new { login });
        }

        public async Task<User?> FindByEmailAsync(string email)
        {
            using var conn = _db.Create();
            return await conn.QuerySingleOrDefaultAsync<User>(
                $"SELECT {Columns} FROM users WHERE email = @email", new { email });
        }

        public async Task<User?> FindByGoogleIdAsync(string googleId)
        {
            using var conn = _db.Create();
            return await conn.QuerySingleOrDefaultAsync<User>(
                $"SELECT {Columns} FROM users WHERE google_id = @googleId", new { googleId });
        }

        public async Task<bool> EmailExistsAsync(string email)
        {
            using var conn = _db.Create();
            return await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM users WHERE email = @email", new { email }) > 0;
        }

        public async Task<bool> UsernameExistsAsync(string username)
        {
            using var conn = _db.Create();
            return await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM users WHERE username = @username", new { username }) > 0;
        }

        public async Task<long> CreateAsync(User user)
        {
            using var conn = _db.Create();
            const string sql = @"
            INSERT INTO users (full_name, username, email, google_id, [password], [role], contact_number, [address])
            OUTPUT INSERTED.user_id
            VALUES (@FullName, @Username, @Email, @GoogleId, @Password, @Role, @ContactNumber, @Address)";
            return await conn.ExecuteScalarAsync<long>(sql, user);
        }

        public async Task LinkGoogleAsync(long userId, string googleId)
        {
            using var conn = _db.Create();
            await conn.ExecuteAsync(
                "UPDATE users SET google_id = @googleId WHERE user_id = @userId",
                new { googleId, userId });
        }
    }
}
    