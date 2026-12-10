using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class PaymentServiceTests
{
    private readonly Mock<IPaymentRepository> _paymentRepo = new();
    private readonly Mock<IReservationRepository> _resRepo = new();
    private readonly Mock<IStayRepository> _stayRepo = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));

    private PaymentService CreateSut(FakeCurrentUser user)
        => new(_paymentRepo.Object, _resRepo.Object, _stayRepo.Object, user, _clock);

    [Fact]
    public async Task RecordAsync_GuestUser_ReturnsStaffOnlyError()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest));

        // Act
        var result = await sut.RecordAsync(1, PaymentTypes.Deposit, PaymentMethods.Cash, 500m, new DateOnly(2026, 7, 1));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Only staff members", result.Error);
    }

    [Fact]
    public async Task RecordAsync_FuturePaymentDate_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));

        // Act
        var result = await sut.RecordAsync(1, PaymentTypes.Deposit, PaymentMethods.Cash, 500m, new DateOnly(2026, 7, 2));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Payment date cannot be in the future.", result.Error);
    }

    [Fact]
    public async Task RecordAsync_AmountExceedsRemainingBalance_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));
        var row = new ReservationRowDto(
            10, 5, "Juan", "j@example.test", "+639171234567",
            1, "101", 1, "Deluxe",
            new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 3), 2,
            ReservationStatuses.Confirmed, DateTime.UtcNow,
            2000m, 0m, 500m, 2, null);
        _stayRepo.Setup(r => r.GetDetailsAsync(10)).ReturnsAsync(row);

        // Act (remaining balance is 1500)
        var result = await sut.RecordAsync(10, PaymentTypes.Partial, PaymentMethods.Cash, 1600m, new DateOnly(2026, 7, 1));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("can't be more than the balance", result.Error);
    }

    [Fact]
    public async Task RecordAsync_ValidPayment_RecordsAndReturnsId()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        var row = new ReservationRowDto(
            10, 5, "Juan", "j@example.test", "+639171234567",
            1, "101", 1, "Deluxe",
            new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 3), 2,
            ReservationStatuses.CheckedIn, DateTime.UtcNow,
            2000m, 0m, 500m, 2, null);
        _stayRepo.Setup(r => r.GetDetailsAsync(10)).ReturnsAsync(row);
        _paymentRepo.Setup(r => r.AddWithDateAsync(10, PaymentTypes.Final, PaymentMethods.Card, It.IsAny<DateTime>(), 1500m, null, null))
            .ReturnsAsync(88);

        // Act
        var result = await sut.RecordAsync(10, PaymentTypes.Final, PaymentMethods.Card, 1500m, new DateOnly(2026, 7, 1));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(88, result.Value);
    }

    [Fact]
    public async Task DeletePaymentAsync_NonAdmin_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));

        // Act
        var result = await sut.DeletePaymentAsync(1);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Only administrators", result.Error);
    }
}

