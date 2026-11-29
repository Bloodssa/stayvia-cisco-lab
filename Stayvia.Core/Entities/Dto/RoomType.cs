namespace db1.Entities.Dto
{
    public record RoomTypeListItem(
        long RoomTypeId,
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        int MaxOccupancy,
        int RoomCount,
        int SeasonalRateCount
    );

    public record SaveRoomTypeRequest(
        string Name,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        int MaxOccupancy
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
