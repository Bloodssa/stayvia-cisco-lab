using db1.Data;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class ServiceRequestServiceTests
{
    private readonly Mock<ISqlConnectionFactory> _factory = new();
    private readonly Mock<IReservationServiceLineRepository> _lineRepo = new();
    private readonly Mock<IStayRepository> _stayRepo = new();
    private readonly Mock<IHotelServiceRepository> _serviceRepo = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));

    private ServiceRequestService CreateSut(FakeCurrentUser user)
        => new(_factory.Object, _lineRepo.Object, _stayRepo.Object, _serviceRepo.Object, user, _clock);

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task RequestAsync_QuantityOutOfRange_ReturnsValidationError(int qty)
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));

        // Act
        var result = await sut.RequestAsync(1, 1, qty);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Quantity must be between 1 and 20.", result.Error);
    }

    [Fact]
    public async Task RequestAsync_GuestHasFivePendingRequests_RejectsSixthRequest()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        var row = new ReservationRowDto(
            1, 10, "Juan", "j@example.test", "+639171234567",
            1, "101", 1, "Deluxe",
            new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 3), 2,
            ReservationStatuses.CheckedIn, DateTime.UtcNow,
            2000m, 0m, 0m, 2, null);
        _stayRepo.Setup(r => r.GetDetailsAsync(1)).ReturnsAsync(row);

        var fivePending = Enumerable.Range(1, 5)
            .Select(i => new ReservationServiceLineDto(i, 1, 1, "Towels", 100m, 1, 100m, ServiceRequestStatuses.Pending, DateTime.UtcNow, null))
            .ToList();
        _lineRepo.Setup(l => l.GetByReservationAsync(1)).ReturnsAsync(fivePending);

        // Act
        var result = await sut.RequestAsync(1, 1, 1);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("5 pending service requests", result.Error);
    }

    [Fact]
    public async Task ApproveAsync_PendingRequestAsStaff_UpdatesStatusToApproved()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));
        _lineRepo.Setup(l => l.GetByIdAsync(44))
            .ReturnsAsync(new ReservationServiceLineDto(44, 1, 1, "Spa", 500m, 1, 500m, ServiceRequestStatuses.Pending, DateTime.UtcNow, null));

        // Act
        var result = await sut.ApproveAsync(44);

        // Assert
        Assert.True(result.Success);
        _lineRepo.Verify(l => l.UpdateStatusAsync(44, ServiceRequestStatuses.Approved), Times.Once);
    }
}

