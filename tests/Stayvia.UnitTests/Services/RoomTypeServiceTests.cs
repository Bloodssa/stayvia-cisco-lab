using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class RoomTypeServiceTests
{
    private readonly Mock<IRoomTypeRepository> _repo = new();

    [Fact]
    public async Task CreateAsync_NonAdminUser_ReturnsForbiddenError()
    {
        // Arrange
        var sut = new RoomTypeService(_repo.Object, FakeCurrentUser.As(UserRoles.FrontDesk));

        // Act
        var result = await sut.CreateAsync(new SaveRoomTypeRequest("Deluxe", 2000m, 2500m, 2));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Only administrators", result.Error);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ReturnsFailure()
    {
        // Arrange
        var sut = new RoomTypeService(_repo.Object, FakeCurrentUser.As(UserRoles.Admin));
        _repo.Setup(r => r.NameExistsAsync("Deluxe", null)).ReturnsAsync(true);

        // Act
        var result = await sut.CreateAsync(new SaveRoomTypeRequest("Deluxe", 2000m, 2500m, 2));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("already exists", result.Error);
    }

    [Theory]
    [InlineData("", 2000, 2500, 2)]
    [InlineData("Deluxe", 0, 2500, 2)]
    [InlineData("Deluxe", 2000, -100, 2)]
    [InlineData("Deluxe", 2000, 2500, 0)]
    [InlineData("Deluxe", 2000, 2500, 21)]
    public async Task CreateAsync_InvalidInputs_ReturnsValidationFailure(string name, decimal weekday, decimal weekend, int maxOcc)
    {
        // Arrange
        var sut = new RoomTypeService(_repo.Object, FakeCurrentUser.As(UserRoles.Admin));

        // Act
        var result = await sut.CreateAsync(new SaveRoomTypeRequest(name, weekday, weekend, maxOcc));

        // Assert
        Assert.False(result.Success);
    }

    [Fact]
    public async Task CreateAsync_ValidAdminRequest_CreatesAndReturnsRoomType()
    {
        // Arrange
        var sut = new RoomTypeService(_repo.Object, FakeCurrentUser.As(UserRoles.Admin));
        _repo.Setup(r => r.NameExistsAsync("Suite", null)).ReturnsAsync(false);
        _repo.Setup(r => r.CreateAsync(It.IsAny<RoomType>())).ReturnsAsync(14);

        // Act
        var result = await sut.CreateAsync(new SaveRoomTypeRequest("  Suite  ", 4000m, 5000m, 4, "Spacious suite"));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(14, result.Value!.RoomTypeId);
        Assert.Equal("Suite", result.Value.Name);
    }
}

