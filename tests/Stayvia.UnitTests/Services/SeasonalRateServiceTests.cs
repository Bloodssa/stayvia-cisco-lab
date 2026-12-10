using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class SeasonalRateServiceTests
{
    private readonly Mock<ISeasonalRateRepository> _seasonalRepo = new();
    private readonly Mock<IRoomTypeRepository> _roomTypeRepo = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));

    private SeasonalRateService CreateSut(FakeCurrentUser user)
        => new(_seasonalRepo.Object, _roomTypeRepo.Object, user, _clock);

    [Fact]
    public async Task CreateAsync_NonAdmin_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.FrontDesk));

        // Act
        var result = await sut.CreateAsync(new SaveSeasonalRateRequest("Peak", new DateOnly(2026, 7, 10), new DateOnly(2026, 7, 15), 1.5m, [1]));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Only administrators", result.Error);
    }

    [Fact]
    public async Task CreateAsync_EndedSeason_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));

        // Act
        var result = await sut.CreateAsync(new SaveSeasonalRateRequest("Past", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), 1.25m, [1]));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("This season has already ended.", result.Error);
    }

    [Fact]
    public async Task CreateAsync_OverlappingSeason_ReturnsConflictError()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        _roomTypeRepo.Setup(r => r.GetAllAsync()).ReturnsAsync([new RoomType { RoomTypeId = 1, Name = "Deluxe" }]);
        _seasonalRepo.Setup(r => r.FindOverlapsAsync(1, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null))
            .ReturnsAsync([new SeasonalRate { SeasonalRateId = 9, Name = "Existing Peak", StartDate = new DateOnly(2026, 7, 5), EndDate = new DateOnly(2026, 7, 20) }]);

        // Act
        var result = await sut.CreateAsync(new SaveSeasonalRateRequest("New Peak", new DateOnly(2026, 7, 10), new DateOnly(2026, 7, 25), 1.5m, [1]));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Existing Peak", result.Error);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_CreatesAndReturnsIds()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        _roomTypeRepo.Setup(r => r.GetAllAsync()).ReturnsAsync([new RoomType { RoomTypeId = 1, Name = "Deluxe" }]);
        _seasonalRepo.Setup(r => r.FindOverlapsAsync(1, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null)).ReturnsAsync([]);
        _seasonalRepo.Setup(r => r.CreateManyAsync(It.IsAny<IReadOnlyList<SeasonalRate>>())).ReturnsAsync([101L]);

        // Act
        var result = await sut.CreateAsync(new SaveSeasonalRateRequest("Holiday", new DateOnly(2026, 7, 10), new DateOnly(2026, 7, 20), 1.4m, [1]));

        // Assert
        Assert.True(result.Success);
        Assert.Equal([101L], result.Value);
    }
}

