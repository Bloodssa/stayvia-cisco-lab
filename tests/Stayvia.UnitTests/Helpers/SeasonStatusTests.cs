using db1.Entities.Enums;
using db1.Helpers;

namespace Stayvia.UnitTests.Helpers;

public class SeasonStatusTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    [Fact]
    public void Compute_EndDateBeforeToday_ReturnsEnded()
    {
        // Act
        var status = SeasonStatus.Compute(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 14), Today);

        // Assert
        Assert.Equal(SeasonStatus.Ended, status);
    }

    [Fact]
    public void Compute_StartDateAfterToday_ReturnsUpcoming()
    {
        // Act
        var status = SeasonStatus.Compute(new DateOnly(2026, 6, 16), new DateOnly(2026, 6, 30), Today);

        // Assert
        Assert.Equal(SeasonStatus.Upcoming, status);
    }

    [Fact]
    public void Compute_TodayInsideRangeInclusive_ReturnsActive()
    {
        // Act
        var statusStart = SeasonStatus.Compute(Today, Today.AddDays(5), Today);
        var statusEnd = SeasonStatus.Compute(Today.AddDays(-5), Today, Today);

        // Assert
        Assert.Equal(SeasonStatus.Active, statusStart);
        Assert.Equal(SeasonStatus.Active, statusEnd);
    }

    [Theory]
    [InlineData(SeasonalRateStatuses.Disabled, SeasonStatus.Disabled)]
    [InlineData(SeasonalRateStatuses.Cancelled, SeasonStatus.Cancelled)]
    public void Compute_DbStatusDisabledOrCancelled_OverridesDates(string dbStatus, string expected)
    {
        // Act
        var status = SeasonStatus.Compute(dbStatus, Today.AddDays(-1), Today.AddDays(5), Today);

        // Assert
        Assert.Equal(expected, status);
    }
}

