using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace db1.Repositories.Implementation
{
    public class UserRepository : IUserRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public UserRepository(ISqlConnectionFactory factory)
            => _factory = factory;

        private const string SelectCols =
            "user_id, full_name, username, email, [password], [role], contact_number, [address], google_id, has_password";

        public async Task<long> CreateAsync(User user)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            const string sql = @"
                INSERT INTO users (full_name, username, email, [password], [role], contact_number, [address], google_id, has_password)
                OUTPUT INSERTED.user_id
                VALUES (@fullName, @username, @email, @password, @role, @contact, @address, @googleId, @hasPassword);";

            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = user.FullName;
            cmd.Parameters.Add("@username", SqlDbType.NVarChar, 50).Value = user.Username;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = user.Email;
            cmd.Parameters.Add("@password", SqlDbType.VarChar, 100).Value = user.Password;
            cmd.Parameters.Add("@role", SqlDbType.VarChar, 10).Value = user.Role;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = user.ContactNumber;
            cmd.Parameters.Add("@address", SqlDbType.NVarChar, 255).Value = user.Address;
            cmd.Parameters.Add("@googleId", SqlDbType.NVarChar, 100).Value = (object?)user.GoogleId ?? DBNull.Value;
            cmd.Parameters.Add("@hasPassword", SqlDbType.Bit).Value = user.HasPassword;

            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        public async Task<User?> GetByIdAsync(long userId)
        {
            string sql = $"SELECT {SelectCols} FROM users WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            await using var reader = await cmd.ExecuteReaderAsync();

            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByUsernameOrEmailAsync(string identifier)
        {
            string sql = $"SELECT TOP 1 {SelectCols} FROM users WHERE username = @id OR email = @id";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@id", SqlDbType.NVarChar).Value = identifier;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByGoogleIdAsync(string googleId)
        {
            string sql = $"SELECT TOP 1 {SelectCols} FROM users WHERE google_id = @g";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@g", SqlDbType.NVarChar, 100).Value = googleId;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            string sql = $"SELECT TOP 1 {SelectCols} FROM users WHERE email = @e";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@e", SqlDbType.NVarChar, 255).Value = email;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task LinkGoogleAsync(long userId, string googleId)
        {
            const string sql = "UPDATE users SET google_id = @g WHERE user_id = @id AND google_id IS NULL";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@g", SqlDbType.NVarChar, 100).Value = googleId;
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            await cmd.ExecuteNonQueryAsync();
        }

        public Task<bool> UsernameExistsAsync(string username)
            => ExistsAsync("username", SqlDbType.NVarChar, 50, username, null);

        public Task<bool> EmailExistsAsync(string email)
            => ExistsAsync("email", SqlDbType.NVarChar, 255, email, null);

        public Task<bool> UsernameExistsAsync(string username, long? excludeId)
            => ExistsAsync("username", SqlDbType.NVarChar, 50, username, excludeId);

        public Task<bool> EmailExistsAsync(string email, long? excludeId)
            => ExistsAsync("email", SqlDbType.NVarChar, 255, email, excludeId);

        public async Task<IReadOnlyList<UserListItem>> GetAllAsync(bool excludeAdmin)
        {
            const string sql = @"
                SELECT user_id, full_name, username, email, [role], contact_number, [address], has_password, google_id
                FROM users
                WHERE (@excludeAdmin = 0 OR [role] <> 'Admin')
                ORDER BY full_name ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@excludeAdmin", SqlDbType.Bit).Value = excludeAdmin;

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<UserListItem>();
            while (await reader.ReadAsync())
            {
                list.Add(new UserListItem(
                    UserId: reader.GetInt64(0),
                    FullName: reader.GetString(1),
                    Username: reader.GetString(2),
                    Email: reader.GetString(3),
                    Role: reader.GetString(4),
                    ContactNumber: reader.GetString(5),
                    Address: reader.GetString(6),
                    HasPassword: !reader.IsDBNull(7) && reader.GetBoolean(7),
                    IsGoogleLinked: !reader.IsDBNull(8)));
            }
            return list;
        }

        public async Task<bool> UpdateAsync(User user)
        {
            const string sql = @"
                UPDATE users
                SET full_name      = @fullName,
                    username       = @username,
                    email          = @email,
                    [role]         = @role,
                    contact_number = @contact,
                    [address]      = @address
                WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = user.UserId;
            cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = user.FullName;
            cmd.Parameters.Add("@username", SqlDbType.NVarChar, 50).Value = user.Username;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = user.Email;
            cmd.Parameters.Add("@role", SqlDbType.VarChar, 10).Value = user.Role;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = user.ContactNumber;
            cmd.Parameters.Add("@address", SqlDbType.NVarChar, 255).Value = user.Address;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateProfileAsync(long userId, string fullName, string email, string contactNumber, string address)
        {
            const string sql = @"
                UPDATE users
                SET full_name      = @fullName,
                    email          = @email,
                    contact_number = @contact,
                    [address]      = @address
                WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = email;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = contactNumber;
            cmd.Parameters.Add("@address", SqlDbType.NVarChar, 255).Value = address;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdatePasswordAsync(long userId, string hashedPassword)
        {
            const string sql = "UPDATE users SET [password] = @password WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@password", SqlDbType.VarChar, 100).Value = hashedPassword;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> SetPasswordAsync(long userId, string hashedPassword)
        {
            const string sql = "UPDATE users SET [password] = @password, has_password = 1 WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@password", SqlDbType.VarChar, 100).Value = hashedPassword;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task SetGoogleIdAsync(long userId, string googleId)
        {
            const string sql = "UPDATE users SET google_id = @g WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@g", SqlDbType.NVarChar, 100).Value = googleId;
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ClearGoogleIdAsync(long userId)
        {
            const string sql = "UPDATE users SET google_id = NULL WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<bool> CompleteProfileAsync(long userId, string fullName, string contactNumber, string address)
        {
            const string sql = @"
                UPDATE users
                SET full_name      = @fullName,
                    contact_number = @contact,
                    [address]      = @address
                WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = contactNumber;
            cmd.Parameters.Add("@address", SqlDbType.NVarChar, 255).Value = address;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> RemoveGoogleLinkAsync(long userId)
        {
            const string sql = "UPDATE users SET google_id = NULL WHERE user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        // Helpers
        private async Task<bool> ExistsAsync(string column, SqlDbType type, int size, string value, long? excludeId)
        {
            string sql = excludeId.HasValue
                ? $"SELECT COUNT(1) FROM users WHERE LOWER({column}) = LOWER(@v) AND user_id <> @excludeId"
                : $"SELECT COUNT(1) FROM users WHERE {column} = @v";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@v", type, size).Value = value;
            if (excludeId.HasValue)
                cmd.Parameters.Add("@excludeId", SqlDbType.BigInt).Value = excludeId.Value;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private static User Map(SqlDataReader r) => new()
        {
            UserId = r.GetInt64(0),
            FullName = r.GetString(1),
            Username = r.GetString(2),
            Email = r.GetString(3),
            Password = r.GetString(4),
            Role = r.GetString(5),
            ContactNumber = r.GetString(6),
            Address = r.GetString(7),
            GoogleId = r.IsDBNull(8) ? null : r.GetString(8),
            HasPassword = !r.IsDBNull(9) && r.GetBoolean(9)
        };
    }
}