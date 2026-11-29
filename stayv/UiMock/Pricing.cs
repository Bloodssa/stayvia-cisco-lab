namespace stayv.UiMock;

public record NightlyQuote(
    DateOnly Date,
    string Kind,
    decimal Rate);

public record StayQuote(
    IReadOnlyList<NightlyQuote> Nights,
    decimal RoomSubtotal,
    decimal ServicesSubtotal,
    decimal Total,
    bool HasSeasonalRate,
    string? SeasonName);

public static class Pricing
{
    public static readonly DayOfWeek[] WeekendDays = [DayOfWeek.Friday, DayOfWeek.Saturday];

    public static bool IsWeekend(DateOnly date)
        => Array.IndexOf(WeekendDays, date.DayOfWeek) >= 0;

    public static (decimal Rate, string Kind, string? SeasonName) NightlyRate(
        RoomTypeRow roomType,
        DateOnly date,
        IEnumerable<SeasonalRateRow> seasonalRates)
    {
        var weekend = IsWeekend(date);
        var baseRate = weekend ? roomType.base_week_end_rate : roomType.base_week_day_rate;
        var baseKind = weekend ? "Weekend" : "Weekday";

        var season = seasonalRates
            .Where(s => s.room_type_id == roomType.room_type_id && s.start_date <= date && date <= s.end_date)
            .OrderByDescending(s => s.rate_multiplier)
            .FirstOrDefault();

        if (season is null)
        {
            return (baseRate, baseKind, null);
        }

        var adjusted = Math.Round(baseRate * season.rate_multiplier, 2);
        return (adjusted, $"{baseKind} · {season.name} (×{season.rate_multiplier:0.00})", season.name);
    }

    public static decimal LowestCurrentRate(RoomTypeRow roomType, IEnumerable<SeasonalRateRow> seasonalRates, DateOnly today)
    {
        var (weekday, _, _) = NightlyRate(roomType, NextWeekday(today), seasonalRates);
        var (weekend, _, _) = NightlyRate(roomType, NextWeekend(today), seasonalRates);
        return Math.Min(weekday, weekend);
    }

    public static StayQuote Quote(
        RoomTypeRow roomType,
        DateOnly checkIn,
        DateOnly checkOut,
        IEnumerable<SeasonalRateRow> seasonalRates,
        IEnumerable<(ServiceRow Service, int Quantity)>? services = null)
    {
        var nightsCount = Math.Max(1, checkOut.DayNumber - checkIn.DayNumber);
        var nights = new List<NightlyQuote>(nightsCount);
        string? seasonName = null;

        for (var i = 0; i < nightsCount; i++)
        {
            var date = checkIn.AddDays(i);
            var (rate, kind, sName) = NightlyRate(roomType, date, seasonalRates);
            if (sName is not null) seasonName ??= sName;
            nights.Add(new NightlyQuote(date, kind, rate));
        }

        var roomSubtotal = nights.Sum(n => n.Rate);
        var servicesSubtotal = services?.Sum(s => s.Service.price * Math.Max(1, s.Quantity)) ?? 0m;
        return new StayQuote(
            nights,
            roomSubtotal,
            servicesSubtotal,
            roomSubtotal + servicesSubtotal,
            seasonName is not null,
            seasonName);
    }

    private static DateOnly NextWeekday(DateOnly start)
    {
        for (var i = 0; i < 7; i++)
        {
            var d = start.AddDays(i);
            if (!IsWeekend(d)) return d;
        }
        return start;
    }

    private static DateOnly NextWeekend(DateOnly start)
    {
        for (var i = 0; i < 7; i++)
        {
            var d = start.AddDays(i);
            if (IsWeekend(d)) return d;
        }
        return start;
    }
}

