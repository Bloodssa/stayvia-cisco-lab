using db1.Helpers;

namespace Stayvia.UnitTests.Helpers;

public class PasswordHasherTests
{
    private readonly PasswordHasher _sut = new();

    [Fact]
    public void Hash_ValidPassword_ReturnsFormattedV1Hash()
    {
        // Arrange
        const string password = "StrongPassword123!";

        // Act
        var hash = _sut.Hash(password);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(hash));
        var parts = hash.Split('.');
        Assert.Equal(4, parts.Length);
        Assert.Equal("v1", parts[0]);
        Assert.Equal("210000", parts[1]);
    }

    [Fact]
    public void Hash_SamePasswordCalledTwice_ProducesUniqueSaltsAndHashes()
    {
        // Arrange
        const string password = "SamePassword99!";

        // Act
        var hash1 = _sut.Hash(password);
        var hash2 = _sut.Hash(password);

        // Assert
        Assert.NotEqual(hash1, hash2);
        Assert.True(_sut.Verify(password, hash1));
        Assert.True(_sut.Verify(password, hash2));
    }

    [Fact]
    public void Verify_MatchingPassword_ReturnsTrue()
    {
        // Arrange
        const string password = "MySecretPassword1";
        var stored = _sut.Hash(password);

        // Act
        var result = _sut.Verify(password, stored);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        // Arrange
        var stored = _sut.Hash("CorrectPassword1!");

        // Act
        var result = _sut.Verify("WrongPassword1!", stored);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData("", "v1.210000.AAAA.BBBB")]
    [InlineData("password", "")]
    [InlineData("password", "   ")]
    [InlineData("password", "invalid-format")]
    [InlineData("password", "v2.210000.AAAA.BBBB")]
    [InlineData("password", "v1.0.AAAA.BBBB")]
    [InlineData("password", "v1.-5.AAAA.BBBB")]
    [InlineData("password", "v1.210000.not-base64!.not-base64!")]
    public void Verify_InvalidOrMalformedInputs_ReturnsFalse(string password, string storedHash)
    {
        // Act
        var result = _sut.Verify(password, storedHash);

        // Assert
        Assert.False(result);
    }
}

