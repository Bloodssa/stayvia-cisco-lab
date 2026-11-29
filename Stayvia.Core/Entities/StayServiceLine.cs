namespace db1.Entities
{
    /// <summary>
    /// Represents an add-on service line attached to a reservation
    /// </summary>
    public class StayServiceLine
    {
        public long ReservationServiceId { get; set; }
        public long ReservationId { get; set; }
        public long ServiceId { get; set; }
        public int Quantity { get; set; }
        public decimal Subtotal { get; set; }
        public string Status { get; set; } = "Approved"; // Pending, Approved, Declined
        public DateTime RequestedAt { get; set; }
        public string? Notes { get; set; }
    }
}

