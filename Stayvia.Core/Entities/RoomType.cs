namespace db1.Entities
{
    /// <summary>
    /// Represents a room type (e.g., Single, Double, Deluxe, Suite)
    /// </summary>
    public class RoomType
    {
        public long RoomTypeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal BaseWeekDayRate { get; set; }
        public decimal BaseWeekEndRate { get; set; }
        public int MaxOccupancy { get; set; }
        public string? Description { get; set; }
    }
}
