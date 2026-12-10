using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using Moq;

namespace Stayvia.UnitTests.Services;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepo = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _sut = new AuthService(_userRepo.Object, _hasher.Object);
    }

    private static RegisterRequest ValidRegisterRequest() => new(
        FirstName: "Juan",
        LastName: "Dela Cruz",
        Username: "juandc",
        Email: "juan@example.test",
        ContactNumber: "09171234567",
        Address: new AddressInput
        {
            HouseNumber = "12",
            Street = "Rizal Street",
            Barangay = "San Jose",
            City = "Makati",
            Province = "Metro Manila",
            PostalCode = "1200",
            Country = "Philippines"
        },
        Password: "Password123!");

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsSuccessfulResult()
    {
        // Arrange
        var user = new User
        {
            UserId = 5,
            Username = "juandc",
            Email = "juan@example.test",
            Password = "hashed-password",
            HasPassword = true,
            Role = UserRoles.Guest
        };
        _userRepo.Setup(r => r.GetByUsernameOrEmailAsync("juandc")).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify("Password123!", "hashed-password")).Returns(true);

        // Act
        var result = await _sut.LoginAsync(new LoginRequest("  juandc ", "Password123!"));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(5, result.Value?.UserId);
    }

    [Fact]
    public async Task LoginAsync_NonexistentAccount_ReturnsFailure()
    {
        // Arrange
        _userRepo.Setup(r => r.GetByUsernameOrEmailAsync("missing")).ReturnsAsync((User?)null);

        // Act
        var result = await _sut.LoginAsync(new LoginRequest("missing", "Password123!"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Invalid username or password.", result.Error);
    }

    [Fact]
    public async Task LoginAsync_InvalidPassword_ReturnsFailure()
    {
        // Arrange
        var user = new User { UserId = 5, Username = "juandc", Password = "hashed", HasPassword = true };
        _userRepo.Setup(r => r.GetByUsernameOrEmailAsync("juandc")).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify("wrong", "hashed")).Returns(false);

        // Act
        var result = await _sut.LoginAsync(new LoginRequest("juandc", "wrong"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Invalid username or password.", result.Error);
    }

    [Fact]
    public async Task LoginAsync_GoogleOnlyAccountWithoutPassword_ReturnsGooglePromptError()
    {
        // Arrange
        var user = new User { UserId = 6, Email = "g@example.test", HasPassword = false };
        _userRepo.Setup(r => r.GetByUsernameOrEmailAsync("g@example.test")).ReturnsAsync(user);

        // Act
        var result = await _sut.LoginAsync(new LoginRequest("g@example.test", "any"));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("Continue with Google", result.Error);
    }

    [Theory]
    [InlineData("", "Password123!")]
    [InlineData("   ", "Password123!")]
    [InlineData("juandc", "")]
    public async Task LoginAsync_MissingCredentials_ReturnsFailureWithoutCallingRepo(string username, string password)
    {
        // Act
        var result = await _sut.LoginAsync(new LoginRequest(username, password));

        // Assert
        Assert.False(result.Success);
        _userRepo.Verify(r => r.GetByUsernameOrEmailAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task RegisterGuestAsync_ValidRequest_CreatesGuestAndReturnsUser()
    {
        // Arrange
        var req = ValidRegisterRequest();
        _userRepo.Setup(r => r.UsernameExistsAsync("juandc")).ReturnsAsync(false);
        _userRepo.Setup(r => r.EmailExistsAsync("juan@example.test")).ReturnsAsync(false);
        _hasher.Setup(h => h.Hash(req.Password)).Returns("hashed_pwd");
        _userRepo.Setup(r => r.CreateAsync(It.IsAny<User>())).ReturnsAsync(101);

        // Act
        var result = await _sut.RegisterGuestAsync(req);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Value);
        Assert.Equal(101, result.Value!.UserId);
        Assert.Equal(UserRoles.Guest, result.Value.Role);
        Assert.Equal("+639171234567", result.Value.ContactNumber);
        Assert.True(result.Value.HasPassword);
    }

    [Fact]
    public async Task RegisterGuestAsync_DuplicateUsername_ReturnsFailure()
    {
        // Arrange
        _userRepo.Setup(r => r.UsernameExistsAsync("juandc")).ReturnsAsync(true);

        // Act
        var result = await _sut.RegisterGuestAsync(ValidRegisterRequest());

        // Assert
        Assert.False(result.Success);
        Assert.Equal("That username is already taken.", result.Error);
        _userRepo.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task RegisterGuestAsync_DuplicateEmail_ReturnsFailure()
    {
        // Arrange
        _userRepo.Setup(r => r.UsernameExistsAsync("juandc")).ReturnsAsync(false);
        _userRepo.Setup(r => r.EmailExistsAsync("juan@example.test")).ReturnsAsync(true);

        // Act
        var result = await _sut.RegisterGuestAsync(ValidRegisterRequest());

        // Assert
        Assert.False(result.Success);
        Assert.Equal("An account with that email already exists.", result.Error);
        _userRepo.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task RegisterGuestAsync_InvalidPhoneNumber_ReturnsValidationError()
    {
        // Arrange
        var req = ValidRegisterRequest() with { ContactNumber = "123" };

        // Act
        var result = await _sut.RegisterGuestAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("phone number", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisterGuestAsync_ShortPassword_ReturnsValidationError()
    {
        // Arrange
        var req = ValidRegisterRequest() with { Password = "short" };

        // Act
        var result = await _sut.RegisterGuestAsync(req);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("8–72 characters", result.Error);
    }

    [Fact]
    public async Task LoginWithGoogleAsync_StaffEmailWithoutLink_RefusesAutoLinkWithStaffEmailCode()
    {
        // Arrange
        var staff = new User { UserId = 2, Email = "admin@example.test", Role = UserRoles.Admin };
        _userRepo.Setup(r => r.GetByGoogleIdAsync("gid-1")).ReturnsAsync((User?)null);
        _userRepo.Setup(r => r.GetByEmailAsync("admin@example.test")).ReturnsAsync(staff);

        // Act
        var result = await _sut.LoginWithGoogleAsync(new GoogleLoginRequest("gid-1", "admin@example.test", "Admin"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("STAFF_EMAIL", result.Error);
        _userRepo.Verify(r => r.LinkGoogleAsync(It.IsAny<long>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LoginWithGoogleAsync_NewGuest_CreatesAccountWithoutPassword()
    {
        // Arrange
        _userRepo.Setup(r => r.GetByGoogleIdAsync("gid-new")).ReturnsAsync((User?)null);
        _userRepo.Setup(r => r.GetByEmailAsync("newguest@example.test")).ReturnsAsync((User?)null);
        _userRepo.Setup(r => r.UsernameExistsAsync(It.IsAny<string>())).ReturnsAsync(false);
        _userRepo.Setup(r => r.CreateAsync(It.IsAny<User>())).ReturnsAsync(77);

        // Act
        var result = await _sut.LoginWithGoogleAsync(new GoogleLoginRequest("gid-new", "NewGuest@example.test", "Maria Clara"));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(77, result.Value!.UserId);
        Assert.False(result.Value.HasPassword);
        Assert.Equal("Maria", result.Value.FirstName);
        Assert.Equal("Clara", result.Value.LastName);
        Assert.Equal(UserRoles.Guest, result.Value.Role);
    }
}

