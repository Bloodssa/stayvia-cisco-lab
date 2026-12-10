using System.Text;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Services;
using db1.Services.Interfaces;
using Moq;
using QuestPDF.Infrastructure;
using stayv.Services;

namespace Stayvia.UnitTests.Services;

public class ReportExportServiceTests
{
    private readonly Mock<IStayService> _staySvc = new();
    private readonly Mock<IRoomService> _roomSvc = new();
    private readonly Mock<IUserService> _userSvc = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly ReportExportService _sut;

    public ReportExportServiceTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        _sut = new ReportExportService(_staySvc.Object, _roomSvc.Object, _userSvc.Object, _clock);
    }

    private static ReservationRowDto SampleRow(long id, long userId, string guestName, DateOnly checkIn) => new(
        ReservationId: id, UserId: userId, GuestName: guestName, GuestEmail: "g@example.test", GuestContact: "+639171234567",
        RoomId: 1, RoomNumber: "101", RoomTypeId: 1, RoomTypeName: "Deluxe",
        CheckInDate: checkIn, CheckOutDate: checkIn.AddDays(2), Nights: 2,
        Status: ReservationStatuses.CheckedOut, DateBooked: DateTime.UtcNow,
        RoomCharges: 3000m, ApprovedAddOns: 500m, AmountPaid: 3500m, NumGuests: 2, Notes: null);

    [Fact]
    public async Task RevenueAsCsvAsync_WithRows_AggregatesByRoomType()
    {
        // Arrange
        IReadOnlyList<RoomTypeRevenueItem> rows =
        [
            new RoomTypeRevenueItem("Deluxe", 2, 4, 7000m)
        ];
        _staySvc.Setup(s => s.GetRevenueByRoomTypeAsync(null, null))
            .ReturnsAsync(ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>.Ok(rows));

        // Act
        var bytes = await _sut.RevenueAsCsvAsync(null, null);
        var csv = Encoding.UTF8.GetString(bytes);

        // Assert
        Assert.Contains("Room Type", csv);
        Assert.Contains("\"Deluxe\",\"2\",\"4\",\"7000.00\"", csv);
    }

    [Fact]
    public async Task RevenueAsPdfAsync_WithRows_GeneratesValidPdfHeader()
    {
        // Arrange
        IReadOnlyList<RoomTypeRevenueItem> rows =
        [
            new RoomTypeRevenueItem("Deluxe", 1, 2, 3500m)
        ];
        _staySvc.Setup(s => s.GetRevenueByRoomTypeAsync(null, null))
            .ReturnsAsync(ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>.Ok(rows));

        // Act
        var pdf = await _sut.RevenueAsPdfAsync(null, null);

        // Assert
        Assert.True(pdf.Length > 100);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [Fact]
    public async Task GuestHistoryAsCsvAsync_PeriodOneWeek_FiltersOutOlderBookings()
    {
        // Arrange (Today is 2026-07-01; 1w cutoff = 2026-06-24)
        var recent = SampleRow(1, 10, "Recent Guest", new DateOnly(2026, 6, 28));
        var old = SampleRow(2, 11, "Old Guest", new DateOnly(2026, 5, 1));
        _staySvc.Setup(s => s.SearchAsync(It.IsAny<ReservationQuery>()))
            .ReturnsAsync(ServiceResult<PagedResult<ReservationRowDto>>.Ok(
                new PagedResult<ReservationRowDto>([recent, old], 2, 1, 500)));

        // Act
        var bytes = await _sut.GuestHistoryAsCsvAsync(guestId: 0, period: "1w");
        var csv = Encoding.UTF8.GetString(bytes);

        // Assert
        Assert.Contains("Recent Guest", csv);
        Assert.DoesNotContain("Old Guest", csv);
    }

    [Fact]
    public async Task BillingAsPdfAsync_AllGuestsSummaryMode_GeneratesValidPdf()
    {
        // Arrange
        _staySvc.Setup(s => s.SearchAsync(It.IsAny<ReservationQuery>()))
            .ReturnsAsync(ServiceResult<PagedResult<ReservationRowDto>>.Ok(
                new PagedResult<ReservationRowDto>([SampleRow(1, 10, "Juan Cruz", new DateOnly(2026, 6, 20))], 1, 1, 500)));

        // Act
        var pdf = await _sut.BillingAsPdfAsync(reservationId: 0, guestId: 0, period: "1y");

        // Assert
        Assert.True(pdf.Length > 100);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}

