using db1.Entities;
using db1.Entities.Dto;
using Stayvia.Core.Helpers;

namespace Stayvia.UnitTests.Helpers;

public class AddressHelperTests
{
    [Fact]
    public void Normalize_NullInput_ReturnsDefaultCountryPhilippines()
    {
        // Arrange & Act
        var result = AddressHelper.Normalize(null, userId: 42);

        // Assert
        Assert.Equal(42, result.UserId);
        Assert.Equal("Philippines", result.Country);
        Assert.Equal(string.Empty, result.Street);
        Assert.Equal(string.Empty, result.City);
        Assert.Null(result.HouseNumber);
    }

    [Fact]
    public void Normalize_TrimsAndCollapsesWhitespace_ReturnsCleanedAddress()
    {
        // Arrange
        var input = new AddressInput
        {
            HouseNumber = "  123   A ",
            Street = "  Rizal   Avenue  ",
            Barangay = "  ",
            City = "  Makati   City ",
            Province = "Metro   Manila",
            PostalCode = " 1200 ",
            Country = "  "
        };

        // Act
        var result = AddressHelper.Normalize(input, userId: 7);

        // Assert
        Assert.Equal(7, result.UserId);
        Assert.Equal("123 A", result.HouseNumber);
        Assert.Equal("Rizal Avenue", result.Street);
        Assert.Null(result.Barangay);
        Assert.Equal("Makati City", result.City);
        Assert.Equal("Metro Manila", result.Province);
        Assert.Equal("1200", result.PostalCode);
        Assert.Equal("Philippines", result.Country);
    }

    [Fact]
    public void IsEmpty_NullOrBlankFields_ReturnsTrue()
    {
        // Arrange
        var blank = new Address { Country = "Philippines" };

        // Assert
        Assert.True(AddressHelper.IsEmpty((Address?)null));
        Assert.True(AddressHelper.IsEmpty(blank));
        Assert.True(AddressHelper.IsEmpty((AddressInput?)null));
        Assert.True(AddressHelper.IsEmpty(new AddressInput()));
    }

    [Fact]
    public void IsEmpty_WithStreet_ReturnsFalse()
    {
        // Arrange
        var addr = new Address { Street = "Ayala Ave" };
        var input = new AddressInput { City = "Cebu" };

        // Assert
        Assert.False(AddressHelper.IsEmpty(addr));
        Assert.False(AddressHelper.IsEmpty(input));
    }

    [Theory]
    [InlineData("1st St", "Makati", "Philippines", true)]
    [InlineData("", "Makati", "Philippines", false)]
    [InlineData("1st St", "", "Philippines", false)]
    [InlineData("1st St", "Makati", "", false)]
    public void IsValid_VariousAddressFields_ReturnsExpected(string street, string city, string country, bool expected)
    {
        // Arrange
        var address = new Address { Street = street, City = city, Country = country };

        // Act
        var actual = AddressHelper.IsValid(address);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Format_CompleteAddress_JoinsPartsWithCommas()
    {
        // Arrange
        var address = new Address
        {
            HouseNumber = "12B",
            Street = "Roxas Blvd",
            Barangay = "Brgy 1",
            City = "Pasay",
            Province = "Metro Manila",
            PostalCode = "1300",
            Country = "Philippines"
        };

        // Act
        var formatted = AddressHelper.Format(address);

        // Assert
        Assert.Equal("12B Roxas Blvd, Brgy 1, Pasay, Metro Manila, 1300, Philippines", formatted);
    }

    [Theory]
    [InlineData(null, "", "")]
    [InlineData("   ", "", "")]
    [InlineData("Maria", "Maria", "")]
    [InlineData("Juan Dela Cruz", "Juan", "Dela Cruz")]
    [InlineData("  Ana   Maria  Santos ", "Ana", "Maria Santos")]
    public void SplitFullName_VariousInputs_SplitsFirstAndRemainingParts(string? fullName, string expectedFirst, string expectedLast)
    {
        // Act
        var (first, last) = AddressHelper.SplitFullName(fullName);

        // Assert
        Assert.Equal(expectedFirst, first);
        Assert.Equal(expectedLast, last);
    }
}

