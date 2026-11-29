namespace db1.Entities.Dto
{
    public record CreateRoomRequest(
        long RoomTypeId,
        string RoomNumber,
        short FloorNumber,
        string Status,
        List<string> ImageFilePaths);

    public record UpdateRoomRequest(
        long RoomId,
        long RoomTypeId,
        string RoomNumber,
        short FloorNumber,
        string Status);

    public record RoomListItem(
        long RoomId,
        long RoomTypeId,
        string RoomTypeName,
        string RoomNumber,
        short FloorNumber,
        string Status,
        decimal BaseWeekDayRate,
        decimal BaseWeekEndRate,
        byte MaxOccupancy,
        string? PrimaryImagePath);
}
