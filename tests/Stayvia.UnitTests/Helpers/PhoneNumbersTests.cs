using Stayvia.Core.Helpers;

namespace Stayvia.UnitTests.Helpers;

public class PhoneNumbersTests
{
    [Theory]
    [InlineData("+63", "0917 123 4567", "+639171234567")]
    [InlineData("+63", "9171234567", "+639171234567")]
    [InlineData("+1", "(415) 555-0199", "+14155550199")]
    [InlineData("+63", "+65 8123 4567", "+6581234567")]
    [InlineData(null, "09171234567", "+639171234567")]
    [InlineData("+63", "   ", "")]
    public void Normalize_VariousInputs_ReturnsExpectedE164(string? code, string? national, string expected)
    {
        // Act
        var result = PhoneNumbers.Normalize(code, national);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("+639171234567", true)]
    [InlineData("+63281234567", true)]
    [InlineData("+14155550199", true)]
    [InlineData("+63123456789", false)]   // PH invalid leading digit 1
    [InlineData("+63917123", false)]      // PH too short
    [InlineData("09171234567", false)]    // missing +
    [InlineData("+123456", false)]        // fewer than 8 digits
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsValid_VariousPhoneNumbers_ReturnsExpected(string? e164, bool expected)
    {
        // Act
        var actual = PhoneNumbers.IsValid(e164);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Format_ValidPhilippineMobile_FormatsReadableSpacing()
    {
        // Act
        var formatted = PhoneNumbers.Format("+639171234567");

        // Assert
        Assert.Equal("+63 917 123 4567", formatted);
    }

    [Fact]
    public void TrySplit_ValidKnownCountryCode_SplitsCodeAndNationalDigits()
    {
        // Act
        var ok = PhoneNumbers.TrySplit("+639171234567", out var code, out var national);

        // Assert
        Assert.True(ok);
        Assert.Equal("+63", code);
        Assert.Equal("9171234567", national);
    }
}

