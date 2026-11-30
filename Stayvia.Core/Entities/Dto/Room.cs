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

    public record SaveRoomRequest(
        long RoomTypeId,
        string RoomNumber,
        int FloorNumber,
        string Status);

    public record AddRoomImageRequest(
        long RoomId,
        string ImagePath);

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
        string? PrimaryImagePath,
        int ImageCount = 0,
        int ReservationCount = 0,
        string? RoomTypeDescription = null);

    public record RoomDetails(
        Room Room,
        string RoomTypeName,
        List<RoomImage> Images);
}
