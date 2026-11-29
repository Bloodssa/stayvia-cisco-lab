namespace db1.Entities
{
    /// <summary>
    /// Represents a room image
    /// </summary>
    public class RoomImage
    {
        public long RoomImageId { get; set; }
        public long RoomId { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
    }
}
