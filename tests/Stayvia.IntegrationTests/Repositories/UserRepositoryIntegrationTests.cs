using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Implementation;
using db1.Services.Implementation;
using Microsoft.Data.SqlClient;
using Stayvia.IntegrationTests.Fixtures;

namespace Stayvia.IntegrationTests.Repositories;

[Collection("Database")]
public sealed class UserRepositoryIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerTestDatabaseFixture _db;
    private readonly UserRepository _repo;
    private readonly AuthService _authService;

    public UserRepositoryIntegrationTests(SqlServerTestDatabaseFixture db)
    {
        _db = db;
        _repo = new UserRepository(db.ConnectionFactory);
        _authService = new AuthService(_repo, new PasswordHasher());
    }

    public Task InitializeAsync() => _db.ResetDataAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RegisterAndLogin_ValidGuestWithAddress_PersistsAndAuthenticatesAgainstSqlServer()
    {
        // Arrange
        var req = new RegisterRequest(
            FirstName: "Juan",
            LastName: "Dela Cruz",
            Username: "juandelacruz",
            Email: "juan@stayvia.test",
            ContactNumber: "09171234567",
            Address: new AddressInput
            {
                HouseNumber = "10A",
                Street = "Magsaysay Blvd",
                Barangay = "San Isidro",
                City = "Angeles",
                Province = "Pampanga",
                PostalCode = "2009",
                Country = "Philippines"
            },
            Password: "Password123!");

        // Act
        var regResult = await _authService.RegisterGuestAsync(req);
        var loginResult = await _authService.LoginAsync(new LoginRequest("juandelacruz", "Password123!"));

        // Assert
        Assert.True(regResult.Success, regResult.Error);
        Assert.True(loginResult.Success, loginResult.Error);
        Assert.NotNull(loginResult.Value);
        Assert.Equal("Juan Dela Cruz", loginResult.Value!.FullName);
        Assert.NotNull(loginResult.Value.Address);
        Assert.Equal("Magsaysay Blvd", loginResult.Value.Address!.Street);
        Assert.Equal("Angeles", loginResult.Value.Address.City);
    }

    [Fact]
    public async Task UpdateProfileAsync_ExistingUser_UpdatesAddressWithoutCreatingDuplicateAddressRows()
    {
        // Arrange
        var reg = await _authService.RegisterGuestAsync(new RegisterRequest(
            "Ana", "Reyes", "anareyes", "ana@stayvia.test", "09171234568",
            new AddressInput { Street = "Old Street", City = "Manila", Country = "Philippines" },
            "Password123!"));
        Assert.True(reg.Success);
        long userId = reg.Value!.UserId;

        var updatedAddress = new Address
        {
            UserId = userId,
            Street = "New Avenue",
            City = "Clark",
            Country = "Philippines"
        };

        // Act
        await _repo.UpdateProfileAsync(userId, "Ana", "Santos", "ana@stayvia.test", "+639171234568", updatedAddress);
        var loaded = await _repo.GetByIdAsync(userId);

        // Assert
        Assert.NotNull(loaded);
        Assert.Equal("Santos", loaded!.LastName);
        Assert.Equal("New Avenue", loaded.Address?.Street);
        Assert.Equal("Clark", loaded.Address?.City);

        await using var conn = await _db.ConnectionFactory.CreateAndOpenAsync();
        await using var cmd = new SqlCommand("SELECT COUNT(*) FROM addresses WHERE user_id = @id", conn);
        cmd.Parameters.AddWithValue("@id", userId);
        int count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task CreateAsync_DuplicateEmail_ThrowsUniqueConstraintSqlException()
    {
        // Arrange
        var user1 = new User
        {
            FirstName = "First",
            LastName = "User",
            Username = "userone",
            Email = "dup@stayvia.test",
            Password = "hash",
            Role = UserRoles.Guest,
            ContactNumber = "+639171234561",
            HasPassword = true
        };
        var user2 = new User
        {
            FirstName = "Second",
            LastName = "User",
            Username = "usertwo",
            Email = "dup@stayvia.test",
            Password = "hash",
            Role = UserRoles.Guest,
            ContactNumber = "+639171234562",
            HasPassword = true
        };

        await _repo.CreateAsync(user1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<SqlException>(() => _repo.CreateAsync(user2));
        Assert.True(ex.Number is 2601 or 2627);
    }
}

