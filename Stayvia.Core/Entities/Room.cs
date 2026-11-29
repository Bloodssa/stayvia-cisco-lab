namespace db1.Entities
{
    /// <summary>
    /// Represents a hotel room
    /// </summary>
    public class Room
    {
        public long RoomId { get; set; }
        public long RoomTypeId { get; set; }
        public string RoomNumber { get; set; } = string.Empty;
        public short FloorNumber { get; set; }
        public string Status { get; set; } = "Vacant"; // Vacant, Occupied, Maintenance
    }
}
