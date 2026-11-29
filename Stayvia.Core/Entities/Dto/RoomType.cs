namespace db1.Entities.Dto
{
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

