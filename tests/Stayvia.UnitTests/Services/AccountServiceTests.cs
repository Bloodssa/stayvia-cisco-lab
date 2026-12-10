using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class AccountServiceTests
{
    private readonly Mock<IUserRepository> _userRepo = new();
    private readonly Mock<IPasswordHasher> _hasher = new();

    private AccountService CreateSut(FakeCurrentUser current)
        => new(_userRepo.Object, _hasher.Object, current);

    [Fact]
    public async Task GetProfileAsync_NotLoggedIn_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.Anonymous());

        // Act
        var result = await sut.GetProfileAsync();

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Please log in.", result.Error);
    }

    [Fact]
    public async Task UpdateProfileAsync_GoogleLinkedUserChangesEmail_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        _userRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User
        {
            UserId = 10,
            Email = "linked@example.test",
            GoogleId = "google-123",
            ContactNumber = "+639171234567"
        });

        var req = new UpdateProfileRequest(
            FirstName: "Juan",
            LastName: "Cruz",
            Email: "different@example.test",
            ContactNumber: "09171234567",
            Address: new AddressInput { Street = "1st St", City = "Manila", Country = "Philippines" });

        // Act
        var result = await sut.UpdateProfileAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Google sign-in", result.Error);
    }

    [Fact]
    public async Task ChangePasswordAsync_ValidCurrentAndNewPassword_UpdatesPassword()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        _userRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User
        {
            UserId = 10,
            HasPassword = true,
            Password = "old-hash"
        });
        _hasher.Setup(h => h.Verify("OldPass123", "old-hash")).Returns(true);
        _hasher.Setup(h => h.Hash("NewPass456")).Returns("new-hash");

        // Act
        var result = await sut.ChangePasswordAsync(new ChangePasswordRequest("OldPass123", "NewPass456", "NewPass456"));

        // Assert
        Assert.True(result.Success);
        _userRepo.Verify(r => r.UpdatePasswordAsync(10, "new-hash"), Times.Once);
    }

    [Fact]
    public async Task ChangePasswordAsync_MismatchedConfirmation_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        _userRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User
        {
            UserId = 10,
            HasPassword = true,
            Password = "old-hash"
        });
        _hasher.Setup(h => h.Verify("OldPass123", "old-hash")).Returns(true);

        // Act
        var result = await sut.ChangePasswordAsync(new ChangePasswordRequest("OldPass123", "NewPass456", "Mismatch456"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Password confirmation does not match.", result.Error);
    }

    [Fact]
    public async Task SetPasswordAsync_UserAlreadyHasPassword_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        _userRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User { UserId = 10, HasPassword = true });

        // Act
        var result = await sut.SetPasswordAsync(new SetPasswordRequest("NewPass456", "NewPass456"));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("already have a password", result.Error);
    }

    [Fact]
    public async Task LinkGoogleAsync_GoogleIdAlreadyLinkedToAnotherAccount_ReturnsFailure()
    {
        // Arrange
        var sut = CreateSut(FakeCurrentUser.As(UserRoles.Guest, userId: 10));
        _userRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User
        {
            UserId = 10,
            Email = "user@example.test",
            GoogleId = null
        });
        _userRepo.Setup(r => r.GetByGoogleIdAsync("gid-1")).ReturnsAsync(new User
        {
            UserId = 99,
            Email = "other@example.test",
            GoogleId = "gid-1"
        });

        // Act
        var result = await sut.LinkGoogleAsync(new LinkGoogleRequest("gid-1", "user@example.test"));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("already connected to another Stayvia account", result.Error);
    }
}

