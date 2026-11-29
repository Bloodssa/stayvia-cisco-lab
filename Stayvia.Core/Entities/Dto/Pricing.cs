namespace db1.Entities.Dto
{
    public record NightlyQuote(
        DateOnly Date,
        string Kind,
        string? SeasonName,
        decimal Rate);

    public record StayQuote(
        IReadOnlyList<NightlyQuote> Nights,
        decimal RoomSubtotal,
        decimal ServicesSubtotal,
        decimal Total,
        bool HasSeasonalRate,
        string? SeasonName);
}

