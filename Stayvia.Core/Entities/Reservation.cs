namespace db1.Entities
{
    /// <summary>
    /// Represents a reservation/booking
    /// </summary>
    public class Reservation
    {
        public long ReservationId { get; set; }
        public long UserId { get; set; }
        public long RoomId { get; set; }
        public DateTime CheckInDate { get; set; }
        public DateTime CheckOutDate { get; set; }
        public string Status { get; set; } = "Pending"; // Pending, Confirmed, CheckedIn, CheckedOut, Cancelled
        public DateTime DateBooked { get; set; }
        public decimal TotalAmount { get; set; }
        public int NumGuests { get; set; } = 1;
        public string? Notes { get; set; }
    }
}
