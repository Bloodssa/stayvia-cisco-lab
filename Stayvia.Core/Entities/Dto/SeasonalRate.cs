namespace db1.Entities.Dto
{
    public record SeasonalRateListItem(
        long SeasonalRateId,
        long RoomTypeId,
        string RoomTypeName,
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        decimal RateMultiplier,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        string Status,
        DateTime? StatusChangedAt,
        string? StatusReason,
        int Nights);

    public record SaveSeasonalRateRequest(
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        decimal RateMultiplier,
        IReadOnlyList<long> RoomTypeIds);
}

