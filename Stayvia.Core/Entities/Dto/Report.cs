namespace db1.Entities.Dto
{
    public record MonthlyRoomTypeRevenue(
        int Year,
        int Month,
        long RoomTypeId,
        string RoomTypeName,
        decimal Revenue);
}

