namespace db1.Entities
{
    /// <summary>
    /// Represents a payment for a reservation
    /// </summary>
    public class Payment
    {
        public long PaymentId { get; set; }
        public long ReservationId { get; set; }
        public string PaymentName { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = "Cash"; // Cash, Card, EWallet, BankTransfer
        public DateTime PaymentDate { get; set; }
        public decimal AmountPaid { get; set; }
    }
}
