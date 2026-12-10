using db1.Data;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services;
using db1.Services.Implementation;
using db1.Services.Interfaces;
using Moq;

namespace Stayvia.UnitTests.Services;

public class StayServiceTests
{
    private readonly Mock<ISqlConnectionFactory> _factory = new();
    private readonly Mock<IStayRepository> _stayRepo = new();
    private readonly Mock<IRoomRepository> _roomRepo = new();
    private readonly Mock<IRoomTypeRepository> _roomTypeRepo = new();
    private readonly Mock<IHotelServiceRepository> _serviceRepo = new();
    private readonly Mock<IReservationServiceLineRepository> _lineRepo = new();
    private readonly Mock<IPaymentRepository> _paymentRepo = new();
    private readonly Mock<IUserRepository> _userRepo = new();
    private readonly Mock<IPricingService> _pricingSvc = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));

    private StayService CreateSut(FakeCurrentUser user) => new(
        _factory.Object,
        _stayRepo.Object,
        _roomRepo.Object,
        _roomTypeRepo.Object,
        _serviceRepo.Object,
        _lineRepo.Object,
        _paymentRepo.Object,
        _userRepo.Object,
        _pricingSvc.Object,
        user,
        _clock);

    [Fact]
    public async Task SearchAsync_GuestUser_ReturnsStaffOnlyError()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest));

        // Act
        var result = await sut.SearchAsync(new ReservationQuery());

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Only staff members can view reservations.", result.Error);
    }

    [Fact]
    public async Task GetMyBookingsAsync_AnonymousUser_ReturnsLoginRequiredError()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.Anonymous());

        // Act
        var result = await sut.GetMyBookingsAsync();

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Please log in", result.Error);
    }

    [Fact]
    public async Task GetBillAsync_DifferentGuestOwnsReservation_ReturnsNotFound()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 99));
        var row = new ReservationRowDto(
            ReservationId: 50, UserId: 10, GuestName: "Other Guest", GuestEmail: "o@example.test", GuestContact: "+639171234567",
            RoomId: 1, RoomNumber: "101", RoomTypeId: 1, RoomTypeName: "Deluxe",
            CheckInDate: new DateOnly(2026, 7, 2), CheckOutDate: new DateOnly(2026, 7, 4), Nights: 2,
            Status: ReservationStatuses.Confirmed, DateBooked: DateTime.UtcNow,
            RoomCharges: 3000m, ApprovedAddOns: 0m, AmountPaid: 0m, NumGuests: 2, Notes: null);

        _stayRepo.Setup(r => r.GetDetailsAsync(50)).ReturnsAsync(row);

        // Act
        var result = await sut.GetBillAsync(50);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Reservation not found.", result.Error);
    }

    [Fact]
    public async Task GetBillAsync_OwnerGuest_ReturnsFullBillWithNightsAndPayments()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        var row = new ReservationRowDto(
            ReservationId: 50, UserId: 10, GuestName: "Juan Cruz", GuestEmail: "j@example.test", GuestContact: "+639171234567",
            RoomId: 1, RoomNumber: "101", RoomTypeId: 1, RoomTypeName: "Deluxe",
            CheckInDate: new DateOnly(2026, 7, 2), CheckOutDate: new DateOnly(2026, 7, 4), Nights: 2,
            Status: ReservationStatuses.Confirmed, DateBooked: DateTime.UtcNow,
            RoomCharges: 3500m, ApprovedAddOns: 350m, AmountPaid: 1000m, NumGuests: 2, Notes: null);

        _stayRepo.Setup(r => r.GetDetailsAsync(50)).ReturnsAsync(row);
        _pricingSvc.Setup(p => p.QuoteAsync(1, row.CheckInDate, row.CheckOutDate, null))
            .ReturnsAsync(ServiceResult<StayQuote>.Ok(new StayQuote(
                [new NightlyQuote(row.CheckInDate, "Weekday", null, 1500m), new NightlyQuote(row.CheckInDate.AddDays(1), "Weekend", null, 2000m)],
                3500m, 0m, 3500m, false, null)));
        _lineRepo.Setup(l => l.GetByReservationAsync(50)).ReturnsAsync([]);
        _paymentRepo.Setup(p => p.GetByReservationIdAsync(50)).ReturnsAsync([
            new PaymentListItem(1, 50, PaymentTypes.Deposit, PaymentMethods.Cash, DateTime.UtcNow, 1000m)
        ]);

        // Act
        var result = await sut.GetBillAsync(50);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(3850m, result.Value!.GrandTotal);
        Assert.Equal(1000m, result.Value.TotalPaid);
        Assert.Equal(2850m, result.Value.Balance);
    }
}

