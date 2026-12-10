using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class ReservationServiceTests
{
    private readonly Mock<IReservationRepository> _resRepo = new();
    private readonly Mock<IUserRepository> _userRepo = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ISqlConnectionFactory> _factory = new();

    private db1.Services.Implementation.ReservationService CreateSut(FakeCurrentUser user)
        => new(_resRepo.Object, _userRepo.Object, _hasher.Object, user, _factory.Object);

    [Fact]
    public async Task CreateAsync_GuestRole_ReturnsStaffOnlyError()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest));
        var req = new CreateReservationRequest(1, 1, DateTime.Today.AddDays(1), DateTime.Today.AddDays(3), []);

        // Act
        var result = await sut.CreateAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Front Desk staff or Admins", result.Error);
    }

    [Fact]
    public async Task CreateAsync_PastCheckInDate_ReturnsValidationFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));
        var req = new CreateReservationRequest(1, 1, DateTime.Today.AddDays(-1), DateTime.Today.AddDays(2), []);

        // Act
        var result = await sut.CreateAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Check-in date cannot be in the past.", result.Error);
    }

    [Fact]
    public async Task CreateAsync_ExceedsThirtyNights_ReturnsValidationFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        var req = new CreateReservationRequest(1, 1, DateTime.Today.AddDays(1), DateTime.Today.AddDays(32), []);

        // Act
        var result = await sut.CreateAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Stay may not exceed 30 nights.", result.Error);
    }

    [Fact]
    public async Task CreateAsync_DuplicateServices_ReturnsValidationFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        var req = new CreateReservationRequest(
            1, 1, DateTime.Today.AddDays(1), DateTime.Today.AddDays(3),
            [new ReservationServiceLine(10, 1), new ReservationServiceLine(10, 2)]);

        // Act
        var result = await sut.CreateAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Duplicate services detected.", result.Error);
    }

    [Fact]
    public async Task CreateAsync_SelectedUserIsNotGuest_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        _userRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new User { UserId = 2, Role = UserRoles.Admin });
        var req = new CreateReservationRequest(2, 1, DateTime.Today.AddDays(1), DateTime.Today.AddDays(3), []);

        // Act
        var result = await sut.CreateAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("The selected user is not a Guest.", result.Error);
    }

    [Fact]
    public async Task ConfirmAsync_PendingReservation_ChangesStatusToConfirmed()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));
        _resRepo.Setup(r => r.GetDetailsByIdAsync(12)).ReturnsAsync(new ReservationDetailsDto(
            12, 5, "Juan Cruz", "+639171234567", "j@example.test", 1, "101", "Deluxe",
            DateTime.Today, DateTime.Today.AddDays(2), 2, "Pending", DateTime.Today, 4000m, 0m, [], []));
        _resRepo.Setup(r => r.ChangeStatusAsync(12, "Pending", "Confirmed")).ReturnsAsync(true);

        // Act
        var result = await sut.ConfirmAsync(12);

        // Assert
        Assert.True(result.Success);
        Assert.True(result.Value);
    }
}
