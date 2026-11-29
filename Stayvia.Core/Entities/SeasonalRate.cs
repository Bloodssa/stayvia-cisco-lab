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
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public decimal RateMultiplier { get; set; }
        public string Status { get; set; } = Enums.SeasonalRateStatuses.Scheduled;
        public DateTime? StatusChangedAt { get; set; }
        public string? StatusReason { get; set; }
    }
}
