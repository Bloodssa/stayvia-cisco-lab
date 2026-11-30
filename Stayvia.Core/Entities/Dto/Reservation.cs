namespace db1.Entities.Dto
{
    public record CreateReservationRequest(
        long GuestUserId,
        long RoomId,
        DateTime CheckInDate,
        DateTime CheckOutDate,
        List<ReservationServiceLine> Services);

    public record UpdateReservationRequest(
        long ReservationId,
        string ExpectedStatus,
        long RoomId,
        DateTime CheckInDate,
        DateTime CheckOutDate,
        List<ReservationServiceLine> Services);

    public record ReservationServiceLine(long ServiceId, int Quantity);

    public record ReservationListItem(
        long ReservationId,
        string GuestName,
        string ContactNumber,
        string Email,
        string RoomNumber,
        string RoomTypeName,
        DateTime CheckInDate,
        DateTime CheckOutDate,
        int Nights,
        string Status,
        decimal TotalAmount,
        decimal AmountPaid)
    {
        public decimal Balance => TotalAmount - AmountPaid;
        public string PaymentStatus => AmountPaid >= TotalAmount && TotalAmount > 0
            ? "Paid in full"
            : (AmountPaid > 0 ? "Partially paid" : "Unpaid");
    }

    public record ReservationSummary(
        long ReservationId,
        string GuestName,
        string RoomNumber,
        DateTime CheckInDate,
        DateTime CheckOutDate,
        decimal TotalAmount,
        string Status);

    public record NightlyBreakdownItem(
        DateTime NightDate,
        decimal Rate,
        string? SeasonLabel,
        decimal Multiplier);

    public record PricingResult(
        decimal RoomTotal,
        decimal ServicesTotal,
        IReadOnlyList<NightlyBreakdownItem> NightlyBreakdown);

    public record AvailableRoomItem(
        long RoomId,
        string RoomNumber,
        string RoomTypeName,
        long RoomTypeId,
        short FloorNumber,
        byte MaxOccupancy,
        decimal WeekDayRate,
        decimal WeekEndRate,
        string Status);

    public record GuestListItem(
        long UserId,
        string FullName,
        string Username,
        string Email,
        string ContactNumber);

    public record ServiceCatalogItem(
        long ServiceId,
        string Name,
        decimal Price);

    public record CreateWalkInGuestRequest(
        string FirstName,
        string LastName,
        string Email,
        string ContactNumber,
        AddressInput? Address);

    public record ReservationServiceDetailItem(
        long ReservationServiceId,
        long ServiceId,
        string ServiceName,
        decimal UnitPrice,
        int Quantity,
        decimal Subtotal);

    public record ReservationDetailsDto(
        long ReservationId,
        long GuestUserId,
        string GuestName,
        string ContactNumber,
        string Email,
        long RoomId,
        string RoomNumber,
        string RoomTypeName,
        DateTime CheckInDate,
        DateTime CheckOutDate,
        int Nights,
        string Status,
        DateTime DateBooked,
        decimal TotalAmount,
        decimal AmountPaid,
        IReadOnlyList<ReservationServiceDetailItem> Services,
        IReadOnlyList<PaymentListItem> Payments)
    {
        public decimal Balance => TotalAmount - AmountPaid;
        public string PaymentStatus => AmountPaid >= TotalAmount && TotalAmount > 0
            ? "Paid in full"
            : (AmountPaid > 0 ? "Partially paid" : "Unpaid");
    }
}
