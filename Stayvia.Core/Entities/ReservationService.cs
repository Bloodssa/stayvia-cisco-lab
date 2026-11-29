namespace db1.Entities
{
    /// <summary>
    /// Represents a service added to a reservation
    /// </summary>
    public class ReservationService
    {
        public long ReservationServiceId { get; set; }
        public long ReservationId { get; set; }
        public long ServiceId { get; set; }
        public int Quantity { get; set; }
        public decimal Subtotal { get; set; }
    }
}
