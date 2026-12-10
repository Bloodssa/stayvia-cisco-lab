using db1.Data;
using Microsoft.Data.SqlClient;

namespace Stayvia.IntegrationTests.Fixtures;

/// <summary>
/// Manages an isolated, disposable SQL Server test database for integration tests.
/// Uses STAYVIA_TEST_CONNECTION_STRING when provided; otherwise provisions a fresh
/// temporary database on (localdb)\MSSQLLocalDB. Never falls back to production/dev db1.
/// </summary>
public sealed class SqlServerTestDatabaseFixture : IAsyncLifetime
{
    private const string LocalDbServer = @"(localdb)\MSSQLLocalDB";
    private bool _ownsDatabase;
    private string _databaseName = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;
    public ISqlConnectionFactory ConnectionFactory => new SqlConnectionFactory(ConnectionString);

    public async Task InitializeAsync()
    {
        var envConn = Environment.GetEnvironmentVariable("STAYVIA_TEST_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(envConn))
        {
            var builder = new SqlConnectionStringBuilder(envConn);
            if (string.Equals(builder.InitialCatalog, "db1", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "STAYVIA_TEST_CONNECTION_STRING must not target the 'db1' database. Provide a dedicated isolated test database.");
            }

            ConnectionString = envConn;
            _ownsDatabase = false;
            await EnsureSchemaAsync();
            return;
        }

        _databaseName = $"Stayvia_Test_{Guid.NewGuid():N}";
        _ownsDatabase = true;

        var masterConnStr = new SqlConnectionStringBuilder
        {
            DataSource = LocalDbServer,
            InitialCatalog = "master",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15
        }.ConnectionString;

        try
        {
            await using var masterConn = new SqlConnection(masterConnStr);
            await masterConn.OpenAsync();

            await using var createCmd = new SqlCommand($"CREATE DATABASE [{_databaseName}];", masterConn);
            await createCmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Unable to provision isolated SQL Server test database on '{LocalDbServer}'. " +
                "Ensure SQL Server LocalDB is running or set STAYVIA_TEST_CONNECTION_STRING to a dedicated test database.",
                ex);
        }

        ConnectionString = new SqlConnectionStringBuilder
        {
            DataSource = LocalDbServer,
            InitialCatalog = _databaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15
        }.ConnectionString;

        await EnsureSchemaAsync();
    }

    public async Task ResetDataAsync()
    {
        const string cleanupSql = @"
            DELETE FROM reservation_services;
            DELETE FROM payments;
            DELETE FROM reservations;
            DELETE FROM seasonal_rates;
            DELETE FROM room_images;
            DELETE FROM rooms;
            DELETE FROM room_types;
            DELETE FROM services;
            DELETE FROM addresses;
            DELETE FROM users;";

        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(cleanupSql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        if (!_ownsDatabase || string.IsNullOrEmpty(_databaseName))
            return;

        try
        {
            var masterConnStr = new SqlConnectionStringBuilder
            {
                DataSource = LocalDbServer,
                InitialCatalog = "master",
                IntegratedSecurity = true,
                TrustServerCertificate = true,
                ConnectTimeout = 15
            }.ConnectionString;

            SqlConnection.ClearAllPools();
            await using var masterConn = new SqlConnection(masterConnStr);
            await masterConn.OpenAsync();

            var dropSql = $@"
                IF DB_ID('{_databaseName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{_databaseName}];
                END";
            await using var dropCmd = new SqlCommand(dropSql, masterConn);
            await dropCmd.ExecuteNonQueryAsync();
        }
        catch
        {
            // Best-effort cleanup of disposable test DB
        }
    }

    private async Task EnsureSchemaAsync()
    {
        const string schemaSql = @"
            IF OBJECT_ID('dbo.users', 'U') IS NULL
            CREATE TABLE dbo.users (
                user_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                username NVARCHAR(50) NOT NULL UNIQUE,
                email NVARCHAR(255) NOT NULL UNIQUE,
                google_id VARCHAR(255) NULL,
                [password] VARCHAR(100) NOT NULL,
                [role] VARCHAR(10) NOT NULL,
                contact_number VARCHAR(25) NOT NULL,
                has_password BIT NOT NULL,
                first_name NVARCHAR(50) NOT NULL,
                last_name NVARCHAR(50) NOT NULL
            );

            IF OBJECT_ID('dbo.addresses', 'U') IS NULL
            CREATE TABLE dbo.addresses (
                address_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                user_id BIGINT NOT NULL UNIQUE,
                house_number NVARCHAR(50) NULL,
                street NVARCHAR(150) NOT NULL,
                barangay NVARCHAR(100) NULL,
                city NVARCHAR(100) NOT NULL,
                province NVARCHAR(100) NULL,
                postal_code VARCHAR(20) NULL,
                country NVARCHAR(80) NOT NULL,
                CONSTRAINT FK_addresses_users FOREIGN KEY (user_id) REFERENCES dbo.users(user_id) ON DELETE CASCADE
            );

            IF OBJECT_ID('dbo.room_types', 'U') IS NULL
            CREATE TABLE dbo.room_types (
                room_type_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [name] NVARCHAR(60) NOT NULL UNIQUE,
                base_week_day_rate DECIMAL(10,2) NOT NULL,
                base_week_end_rate DECIMAL(10,2) NOT NULL,
                max_occupancy TINYINT NOT NULL,
                [description] NVARCHAR(2000) NULL
            );

            IF OBJECT_ID('dbo.rooms', 'U') IS NULL
            CREATE TABLE dbo.rooms (
                room_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                room_type_id BIGINT NOT NULL,
                room_number VARCHAR(12) NOT NULL UNIQUE,
                floor_number SMALLINT NOT NULL,
                [status] VARCHAR(12) NOT NULL,
                CONSTRAINT FK_rooms_room_types FOREIGN KEY (room_type_id) REFERENCES dbo.room_types(room_type_id)
            );

            IF OBJECT_ID('dbo.room_images', 'U') IS NULL
            CREATE TABLE dbo.room_images (
                room_image_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                room_id BIGINT NOT NULL,
                image_path NVARCHAR(255) NOT NULL,
                is_primary BIT NOT NULL,
                CONSTRAINT FK_room_images_rooms FOREIGN KEY (room_id) REFERENCES dbo.rooms(room_id) ON DELETE CASCADE
            );

            IF OBJECT_ID('dbo.seasonal_rates', 'U') IS NULL
            CREATE TABLE dbo.seasonal_rates (
                seasonal_rate_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                room_type_id BIGINT NOT NULL,
                [name] NVARCHAR(80) NOT NULL,
                start_date DATE NOT NULL,
                end_date DATE NOT NULL,
                rate_multiplier DECIMAL(4,2) NOT NULL,
                [status] VARCHAR(10) NOT NULL DEFAULT 'Scheduled',
                status_changed_at DATETIME2 NULL,
                status_reason NVARCHAR(255) NULL,
                CONSTRAINT FK_seasonal_rates_room_types FOREIGN KEY (room_type_id) REFERENCES dbo.room_types(room_type_id)
            );

            IF OBJECT_ID('dbo.services', 'U') IS NULL
            CREATE TABLE dbo.services (
                service_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [name] NVARCHAR(80) NOT NULL UNIQUE,
                price DECIMAL(10,2) NOT NULL
            );

            IF OBJECT_ID('dbo.reservations', 'U') IS NULL
            CREATE TABLE dbo.reservations (
                reservation_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                user_id BIGINT NOT NULL,
                room_id BIGINT NOT NULL,
                check_in_date DATE NOT NULL,
                check_out_date DATE NOT NULL,
                [status] VARCHAR(12) NOT NULL,
                date_booked DATETIME2 NOT NULL,
                total_amount DECIMAL(10,2) NOT NULL,
                num_guests TINYINT NOT NULL DEFAULT 1,
                notes NVARCHAR(500) NULL,
                CONSTRAINT FK_reservations_users FOREIGN KEY (user_id) REFERENCES dbo.users(user_id),
                CONSTRAINT FK_reservations_rooms FOREIGN KEY (room_id) REFERENCES dbo.rooms(room_id)
            );

            IF OBJECT_ID('dbo.payments', 'U') IS NULL
            CREATE TABLE dbo.payments (
                payment_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                reservation_id BIGINT NOT NULL,
                payment_name NVARCHAR(100) NOT NULL,
                payment_method VARCHAR(12) NOT NULL,
                payment_date DATETIME2 NOT NULL,
                amount_paid DECIMAL(10,2) NOT NULL,
                CONSTRAINT FK_payments_reservations FOREIGN KEY (reservation_id) REFERENCES dbo.reservations(reservation_id)
            );

            IF OBJECT_ID('dbo.reservation_services', 'U') IS NULL
            CREATE TABLE dbo.reservation_services (
                reservation_service_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                reservation_id BIGINT NOT NULL,
                service_id BIGINT NOT NULL,
                quantity INT NOT NULL,
                subtotal DECIMAL(10,2) NOT NULL,
                [status] VARCHAR(10) NOT NULL,
                requested_at DATETIME2 NOT NULL,
                notes NVARCHAR(255) NULL,
                CONSTRAINT FK_reservation_services_reservations FOREIGN KEY (reservation_id) REFERENCES dbo.reservations(reservation_id),
                CONSTRAINT FK_reservation_services_services FOREIGN KEY (service_id) REFERENCES dbo.services(service_id)
            );";

        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(schemaSql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}

