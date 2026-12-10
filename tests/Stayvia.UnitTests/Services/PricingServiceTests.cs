using db1.Entities;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class PricingServiceTests
{
    private readonly Mock<IRoomTypeRepository> _roomTypeRepo = new();
    private readonly Mock<ISeasonalRateRepository> _seasonalRepo = new();
    private readonly Mock<IHotelServiceRepository> _serviceRepo = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly PricingService _sut;

    public PricingServiceTests()
    {
        _sut = new PricingService(_roomTypeRepo.Object, _seasonalRepo.Object, _serviceRepo.Object, _clock);
    }

    [Theory]
    [InlineData(2026, 7, 3, true)]  // Friday
    [InlineData(2026, 7, 4, true)]  // Saturday
    [InlineData(2026, 7, 5, false)] // Sunday
    [InlineData(2026, 7, 1, false)] // Wednesday
    public void IsWeekend_DayOfWeek_MatchesFridayAndSaturday(int year, int month, int day, bool expected)
    {
        // Act & Assert
        Assert.Equal(expected, _sut.IsWeekend(new DateOnly(year, month, day)));
    }

    [Fact]
    public void NightlyRate_OverlappingSeasons_AppliesHighestMultiplier()
    {
        // Arrange
        var rt = new RoomType { RoomTypeId = 1, BaseWeekDayRate = 2000m, BaseWeekEndRate = 2500m };
        var date = new DateOnly(2026, 7, 1); // Wednesday (weekday)
        var seasons = new[]
        {
            new SeasonalRate { RoomTypeId = 1, Name = "Summer", StartDate = new DateOnly(2026, 6, 1), EndDate = new DateOnly(2026, 7, 31), RateMultiplier = 1.25m },
            new SeasonalRate { RoomTypeId = 1, Name = "Peak", StartDate = new DateOnly(2026, 7, 1), EndDate = new DateOnly(2026, 7, 5), RateMultiplier = 1.50m }
        };

        // Act
        var (rate, kind, seasonName) = _sut.NightlyRate(rt, date, seasons);

        // Assert
        Assert.Equal(3000.00m, rate);
        Assert.Equal("Peak", seasonName);
        Assert.Contains("Weekday", kind);
    }

    [Fact]
    public async Task QuoteAsync_ValidStayWithServices_ComputesRoomAndServiceTotals()
    {
        // Arrange
        var rt = new RoomType { RoomTypeId = 2, BaseWeekDayRate = 1500m, BaseWeekEndRate = 2000m };
        var checkIn = new DateOnly(2026, 7, 2);  // Thu (weekday)
        var checkOut = new DateOnly(2026, 7, 4); // Sat -> nights: Thu (1500) + Fri (2000) = 3500

        _roomTypeRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(rt);
        _seasonalRepo.Setup(r => r.GetActiveForRangeAsync(checkIn, new DateOnly(2026, 7, 3))).ReturnsAsync([]);
        _serviceRepo.Setup(r => r.GetAllAsync()).ReturnsAsync([
            new db1.Entities.Dto.ServiceListItem(10, "Breakfast", 350m, 0)
        ]);

        // Act
        var result = await _sut.QuoteAsync(2, checkIn, checkOut, [(10, 2)]);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(2, result.Value!.Nights.Count);
        Assert.Equal(3500m, result.Value.RoomSubtotal);
        Assert.Equal(700m, result.Value.ServicesSubtotal);
        Assert.Equal(4200m, result.Value.Total);
    }

    [Fact]
    public async Task QuoteAsync_InvalidRoomTypeId_ReturnsFailure()
    {
        // Act
        var result = await _sut.QuoteAsync(0, new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 3));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Room type not found.", result.Error);
    }
}
