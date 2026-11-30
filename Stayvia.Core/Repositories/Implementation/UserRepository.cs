using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Helpers;
using System.Data;

namespace db1.Repositories.Implementation
{
    public class UserRepository : IUserRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public UserRepository(ISqlConnectionFactory factory)
            => _factory = factory;

        private const string SelectCols = @"
            u.user_id, u.first_name, u.last_name, u.username, u.email, u.[password], u.[role], u.contact_number, u.google_id, u.has_password,
            a.address_id, a.house_number, a.street, a.barangay, a.city, a.province, a.postal_code, a.country";

        private const string FromJoin = @"
            FROM users u
            LEFT JOIN addresses a ON a.user_id = u.user_id";

        public async Task<long> CreateAsync(User user)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            const string sql = @"
                INSERT INTO users (first_name, last_name, username, email, [password], [role], contact_number, google_id, has_password)
                OUTPUT INSERTED.user_id
                VALUES (@firstName, @lastName, @username, @email, @password, @role, @contact, @googleId, @hasPassword);";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@firstName", SqlDbType.NVarChar, 50).Value = user.FirstName;
            cmd.Parameters.Add("@lastName", SqlDbType.NVarChar, 50).Value = user.LastName;
            cmd.Parameters.Add("@username", SqlDbType.NVarChar, 50).Value = user.Username;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = user.Email;
            cmd.Parameters.Add("@password", SqlDbType.VarChar, 100).Value = user.Password;
            cmd.Parameters.Add("@role", SqlDbType.VarChar, 10).Value = user.Role;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = user.ContactNumber;
            cmd.Parameters.Add("@googleId", SqlDbType.NVarChar, 100).Value = (object?)user.GoogleId ?? DBNull.Value;
            cmd.Parameters.Add("@hasPassword", SqlDbType.Bit).Value = user.HasPassword;

            long userId = Convert.ToInt64(await cmd.ExecuteScalarAsync());

            if (user.Address is not null && !AddressHelper.IsEmpty(user.Address))
            {
                await UpsertAddressAsync(conn, tx, userId, user.Address);
            }

            await tx.CommitAsync();
            return userId;
        }

        public async Task<User?> GetByIdAsync(long userId)
        {
            string sql = $"SELECT {SelectCols} {FromJoin} WHERE u.user_id = @id;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;

            await using var reader = await cmd.ExecuteReaderAsync();

            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByUsernameOrEmailAsync(string identifier)
        {
            string sql = $"SELECT TOP 1 {SelectCols} {FromJoin} WHERE u.username = @id OR u.email = @id;";
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@id", SqlDbType.NVarChar, 255).Value = identifier;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByGoogleIdAsync(string googleId)
        {
            string sql = $"SELECT TOP 1 {SelectCols} {FromJoin} WHERE u.google_id = @g;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);

            cmd.Parameters.Add("@g", SqlDbType.NVarChar, 100).Value = googleId;

            await using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            string sql = $"SELECT TOP 1 {SelectCols} {FromJoin} WHERE u.email = @e;";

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
                SELECT u.user_id, u.first_name, u.last_name, u.username, u.email, u.[role], u.contact_number, u.has_password, u.google_id,
                       a.address_id, a.house_number, a.street, a.barangay, a.city, a.province, a.postal_code, a.country
                FROM users u
                LEFT JOIN addresses a ON a.user_id = u.user_id
                WHERE (@excludeAdmin = 0 OR u.[role] <> 'Admin')
                ORDER BY u.first_name ASC, u.last_name ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@excludeAdmin", SqlDbType.Bit).Value = excludeAdmin;

            await using var reader = await cmd.ExecuteReaderAsync();
            var list = new List<UserListItem>();
            while (await reader.ReadAsync())
            {
                long userId = reader.GetInt64(0);
                string firstName = reader.GetString(1);
                string lastName = reader.GetString(2);
                string fullName = $"{firstName} {lastName}".Trim();

                Address? address = reader.IsDBNull(9) ? null : new Address
                {
                    AddressId = reader.GetInt64(9),
                    UserId = userId,
                    HouseNumber = reader.IsDBNull(10) ? null : reader.GetString(10),
                    Street = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                    Barangay = reader.IsDBNull(12) ? null : reader.GetString(12),
                    City = reader.IsDBNull(13) ? string.Empty : reader.GetString(13),
                    Province = reader.IsDBNull(14) ? null : reader.GetString(14),
                    PostalCode = reader.IsDBNull(15) ? null : reader.GetString(15),
                    Country = reader.IsDBNull(16) ? "Philippines" : reader.GetString(16)
                };

                list.Add(new UserListItem(
                    UserId: userId,
                    FirstName: firstName,
                    LastName: lastName,
                    FullName: fullName,
                    Username: reader.GetString(3),
                    Email: reader.GetString(4),
                    Role: reader.GetString(5),
                    ContactNumber: reader.GetString(6),
                    Address: address,
                    HasPassword: !reader.IsDBNull(7) && reader.GetBoolean(7),
                    IsGoogleLinked: !reader.IsDBNull(8)));
            }
            return list;
        }

        public async Task<bool> UpdateAsync(User user)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            const string sql = @"
                UPDATE users
                SET first_name     = @firstName,
                    last_name      = @lastName,
                    username       = @username,
                    email          = @email,
                    [role]         = @role,
                    contact_number = @contact
                WHERE user_id = @id;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = user.UserId;
            cmd.Parameters.Add("@firstName", SqlDbType.NVarChar, 50).Value = user.FirstName;
            cmd.Parameters.Add("@lastName", SqlDbType.NVarChar, 50).Value = user.LastName;
            cmd.Parameters.Add("@username", SqlDbType.NVarChar, 50).Value = user.Username;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = user.Email;
            cmd.Parameters.Add("@role", SqlDbType.VarChar, 10).Value = user.Role;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = user.ContactNumber;

            int affected = await cmd.ExecuteNonQueryAsync();
            if (affected > 0 && user.Address is not null && !AddressHelper.IsEmpty(user.Address))
            {
                await UpsertAddressAsync(conn, tx, user.UserId, user.Address);
            }

            await tx.CommitAsync();
            return affected > 0;
        }

        public async Task<bool> UpdateProfileAsync(long userId, string firstName, string lastName, string email, string contactNumber, Address address)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            const string sql = @"
                UPDATE users
                SET first_name     = @firstName,
                    last_name      = @lastName,
                    email          = @email,
                    contact_number = @contact
                WHERE user_id = @id;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@firstName", SqlDbType.NVarChar, 50).Value = firstName;
            cmd.Parameters.Add("@lastName", SqlDbType.NVarChar, 50).Value = lastName;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 255).Value = email;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = contactNumber;

            int affected = await cmd.ExecuteNonQueryAsync();
            if (affected > 0 && !AddressHelper.IsEmpty(address))
            {
                await UpsertAddressAsync(conn, tx, userId, address);
            }

            await tx.CommitAsync();
            return affected > 0;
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

        public async Task<bool> CompleteProfileAsync(long userId, string firstName, string lastName, string contactNumber, Address address)
        {
            await using var conn = await _factory.CreateAndOpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            const string sql = @"
                UPDATE users
                SET first_name     = @firstName,
                    last_name      = @lastName,
                    contact_number = @contact
                WHERE user_id = @id;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@firstName", SqlDbType.NVarChar, 50).Value = firstName;
            cmd.Parameters.Add("@lastName", SqlDbType.NVarChar, 50).Value = lastName;
            cmd.Parameters.Add("@contact", SqlDbType.VarChar, 25).Value = contactNumber;

            int affected = await cmd.ExecuteNonQueryAsync();
            if (affected > 0 && !AddressHelper.IsEmpty(address))
            {
                await UpsertAddressAsync(conn, tx, userId, address);
            }

            await tx.CommitAsync();
            return affected > 0;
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
        private static async Task UpsertAddressAsync(SqlConnection conn, SqlTransaction tx, long userId, Address address)
        {
            const string updateSql = @"
                UPDATE addresses
                SET house_number = @house,
                    street       = @street,
                    barangay     = @brgy,
                    city         = @city,
                    province     = @prov,
                    postal_code  = @postal,
                    country      = @country
                WHERE user_id = @uid;";

            await using var updateCmd = new SqlCommand(updateSql, conn, tx);
            BindAddressParams(updateCmd, userId, address);

            if (await updateCmd.ExecuteNonQueryAsync() > 0)
                return;

            const string insertSql = @"
                INSERT INTO addresses (user_id, house_number, street, barangay, city, province, postal_code, country)
                VALUES (@uid, @house, @street, @brgy, @city, @prov, @postal, @country);";

            await using var insertCmd = new SqlCommand(insertSql, conn, tx);
            BindAddressParams(insertCmd, userId, address);
            await insertCmd.ExecuteNonQueryAsync();
        }

        private static void BindAddressParams(SqlCommand cmd, long userId, Address address)
        {
            cmd.Parameters.Add("@uid", SqlDbType.BigInt).Value = userId;
            cmd.Parameters.Add("@house", SqlDbType.NVarChar, 50).Value = (object?)address.HouseNumber ?? DBNull.Value;
            cmd.Parameters.Add("@street", SqlDbType.NVarChar, 150).Value = address.Street;
            cmd.Parameters.Add("@brgy", SqlDbType.NVarChar, 100).Value = (object?)address.Barangay ?? DBNull.Value;
            cmd.Parameters.Add("@city", SqlDbType.NVarChar, 100).Value = address.City;
            cmd.Parameters.Add("@prov", SqlDbType.NVarChar, 100).Value = (object?)address.Province ?? DBNull.Value;
            cmd.Parameters.Add("@postal", SqlDbType.VarChar, 20).Value = (object?)address.PostalCode ?? DBNull.Value;
            cmd.Parameters.Add("@country", SqlDbType.NVarChar, 100).Value = string.IsNullOrWhiteSpace(address.Country) ? "Philippines" : address.Country;
        }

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

        private static User Map(SqlDataReader r)
        {
            long userId = r.GetInt64(0);
            Address? address = r.IsDBNull(10) ? null : new Address
            {
                AddressId = r.GetInt64(10),
                UserId = userId,
                HouseNumber = r.IsDBNull(11) ? null : r.GetString(11),
                Street = r.IsDBNull(12) ? string.Empty : r.GetString(12),
                Barangay = r.IsDBNull(13) ? null : r.GetString(13),
                City = r.IsDBNull(14) ? string.Empty : r.GetString(14),
                Province = r.IsDBNull(15) ? null : r.GetString(15),
                PostalCode = r.IsDBNull(16) ? null : r.GetString(16),
                Country = r.IsDBNull(17) ? "Philippines" : r.GetString(17)
            };

            return new User
            {
                UserId = userId,
                FirstName = r.GetString(1),
                LastName = r.GetString(2),
                Username = r.GetString(3),
                Email = r.GetString(4),
                Password = r.GetString(5),
                Role = r.GetString(6),
                ContactNumber = r.GetString(7),
                GoogleId = r.IsDBNull(8) ? null : r.GetString(8),
                HasPassword = !r.IsDBNull(9) && r.GetBoolean(9),
                Address = address
            };
        }
    }
}