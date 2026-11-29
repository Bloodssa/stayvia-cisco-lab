namespace db1.Entities
{
    /// <summary>
    /// Represents a seasonal rate adjustment for a room type
    /// </summary>
    public class SeasonalRate
    {
        public long SeasonalRateId { get; set; }
        public long RoomTypeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal RateMultiplier { get; set; }
    }
}
