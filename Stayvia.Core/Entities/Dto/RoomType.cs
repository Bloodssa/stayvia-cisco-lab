namespace db1.Entities.Dto
{
    public record RoomTypeListItem(
        long RoomTypeId,
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        int MaxOccupancy,
        int RoomCount,
        int SeasonalRateCount,
        string? RoomTypeDescription = null
    );

    public record SaveRoomTypeRequest(
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        int MaxOccupancy,
        string? Description = null
    );

    public record CreateRoomTypeRequest(
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        byte MaxOccupancy
    );

    public record UpdateRoomTypeRequest(
        long RoomTypeId,
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        byte MaxOccupancy
    );
}
