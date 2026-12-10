using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using db1.Services.Interfaces;
using Moq;

namespace Stayvia.UnitTests.Services;

public class RoomServiceTests
{
    private readonly Mock<IRoomRepository> _roomRepo = new();
    private readonly Mock<IRoomTypeRepository> _roomTypeRepo = new();
    private readonly Mock<IRoomImageRepository> _imageRepo = new();
    private readonly Mock<IRoomImageStorage> _storage = new();

    private RoomService CreateSut(FakeCurrentUser user)
        => new(_roomRepo.Object, _roomTypeRepo.Object, _imageRepo.Object, _storage.Object, user);

    [Fact]
    public async Task CreateAsync_NonAdmin_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest));

        // Act
        var result = await sut.CreateAsync(new SaveRoomRequest(1, "101", 1, RoomStatuses.Vacant));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Only administrators", result.Error);
    }

    [Fact]
    public async Task CreateAsync_StatusOccupied_RejectsManualOccupiedCreation()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));

        // Act
        var result = await sut.CreateAsync(new SaveRoomRequest(1, "101", 1, RoomStatuses.Occupied));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("check-in and check-out", result.Error);
    }

    [Fact]
    public async Task CreateAsync_DuplicateRoomNumber_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        _roomTypeRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new RoomType { RoomTypeId = 1, Name = "Deluxe" });
        _roomRepo.Setup(r => r.RoomNumberExistsAsync("101", null)).ReturnsAsync(true);

        // Act
        var result = await sut.CreateAsync(new SaveRoomRequest(1, "101", 1, RoomStatuses.Vacant));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Room 101 already exists.", result.Error);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_CreatesRoomAndReturnsId()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Admin));
        _roomTypeRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new RoomType { RoomTypeId = 1, Name = "Deluxe" });
        _roomRepo.Setup(r => r.RoomNumberExistsAsync("205", null)).ReturnsAsync(false);
        _roomRepo.Setup(r => r.CreateAsync(It.IsAny<Room>(), It.IsAny<List<string>>())).ReturnsAsync(55);

        // Act
        var result = await sut.CreateAsync(new SaveRoomRequest(1, "205", 2, RoomStatuses.Vacant));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(55, result.Value);
    }
}
