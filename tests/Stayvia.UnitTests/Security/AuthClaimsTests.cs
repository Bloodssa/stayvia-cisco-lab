using System.Security.Claims;
using db1.Entities;
using db1.Entities.Enums;
using stayv.Security;

namespace Stayvia.UnitTests.Security;

public class AuthClaimsTests
{
    [Fact]
    public void CreatePrincipal_CompleteGuestProfile_SetsAllClaimsAndProfileCompleteTrue()
    {
        // Arrange
        var user = new User
        {
            UserId = 10,
            FirstName = "Juan",
            LastName = "Dela Cruz",
            Username = "juandc",
            Email = "juan@example.test",
            Role = UserRoles.Guest,
            ContactNumber = "+639171234567",
            Address = new Address
            {
                Street = "Rizal Ave",
                City = "Manila",
                Country = "Philippines"
            }
        };

        // Act
        var principal = AuthClaims.CreatePrincipal(user);

        // Assert
        Assert.True(principal.Identity?.IsAuthenticated);
        Assert.Equal("10", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("juandc", principal.FindFirstValue(ClaimTypes.Name));
        Assert.Equal("Juan Dela Cruz", principal.FindFirstValue("full_name"));
        Assert.Equal("juan@example.test", principal.FindFirstValue(ClaimTypes.Email));
        Assert.Equal(UserRoles.Guest, principal.FindFirstValue(ClaimTypes.Role));
        Assert.True(AuthClaims.IsProfileComplete(principal));
    }

    [Fact]
    public void CreatePrincipal_MissingContactOrAddress_SetsProfileCompleteFalse()
    {
        // Arrange
        var user = new User
        {
            UserId = 11,
            FirstName = "Google",
            LastName = "User",
            Username = "guser",
            Email = "g@example.test",
            Role = UserRoles.Guest,
            ContactNumber = "",
            Address = null
        };

        // Act
        var principal = AuthClaims.CreatePrincipal(user);

        // Assert
        Assert.False(AuthClaims.IsProfileComplete(principal));
    }

    [Theory]
    [InlineData(UserRoles.Admin, "/admin")]
    [InlineData(UserRoles.FrontDesk, "/frontdesk")]
    [InlineData(UserRoles.Guest, "/my")]
    public void HomeFor_Role_ReturnsExpectedRoute(string role, string expectedRoute)
    {
        // Arrange
        var user = new User { Role = role };

        // Act & Assert
        Assert.Equal(expectedRoute, AuthClaims.HomeFor(user));
    }

    [Theory]
    [InlineData("/my/rooms", true)]
    [InlineData("/admin/reports", true)]
    [InlineData("https://evil.test", false)]
    [InlineData("//evil.test", false)]
    [InlineData("/\\evil", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSafeLocalUrl_VariousUrls_RejectsOpenRedirects(string? url, bool expected)
    {
        // Act & Assert
        Assert.Equal(expected, AuthClaims.IsSafeLocalUrl(url));
    }
}

