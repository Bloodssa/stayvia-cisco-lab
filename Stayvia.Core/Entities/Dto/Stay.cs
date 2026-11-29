namespace db1.Entities.Dto
{
    public record ReservationQuery(
        string? Status = null,
        DateOnly? From = null,
        DateOnly? To = null,
        string? Search = null,
        string? Sort = null,
        int Page = 1,
        int PageSize = 10);

    public record PagedResult<T>(
        IReadOnlyList<T> Items,
        int TotalCount,
        int Page,
        int PageSize)
    {
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
    }

    public record ReservationRowDto(
        long ReservationId,
        long UserId,
        string GuestName,
        string GuestEmail,
        string GuestContact,
        long RoomId,
        string RoomNumber,
        long RoomTypeId,
        string RoomTypeName,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int Nights,
        string Status,
        DateTime DateBooked,
        decimal RoomCharges,
        decimal ApprovedAddOns,
        decimal AmountPaid,
        int NumGuests,
        string? Notes,
        string RoomStatus = "Vacant")
    {
        public decimal GrandTotal => RoomCharges + ApprovedAddOns;
        public decimal Balance => GrandTotal - AmountPaid;
    }

    public record GuestReservationRequest(
        long RoomId,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int NumGuests,
        string? Notes,
        IReadOnlyList<(long ServiceId, int Quantity)> AddOns,
        bool AllowOverlap = false);

    public record StaffReservationRequest(
        long GuestUserId,
        long RoomId,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int NumGuests,
        string? Notes,
        IReadOnlyList<(long ServiceId, int Quantity)> AddOns,
        string? InitialPaymentType = null,
        string? InitialPaymentMethod = null,
        decimal? InitialPaymentAmount = null);

    public record ReservationServiceLineDto(
        long ReservationServiceId,
        long ReservationId,
        long ServiceId,
        string ServiceName,
        decimal UnitPrice,
        int Quantity,
        decimal Subtotal,
        string Status,
        DateTime RequestedAt,
        string? Notes,
        string? GuestName = null,
        string? RoomNumber = null);

    public record ReservationBill(
        ReservationRowDto Reservation,
        IReadOnlyList<NightlyQuote> Nights,
        IReadOnlyList<ReservationServiceLineDto> AddOns,
        IReadOnlyList<PaymentListItem> Payments,
        decimal RoomCharges,
        decimal ApprovedAddOns,
        decimal GrandTotal,
        decimal TotalPaid)
    {
        public decimal Balance => GrandTotal - TotalPaid;
    }

    public record StayQuoteResult(
        bool IsAvailable,
        string? UnavailableReason,
        StayQuote Quote,
        RoomListItem Room,
        RoomType RoomType);

    public record DashboardStatsDto(
        int TotalRooms,
        int VacantRooms,
        int OccupiedRooms,
        int MaintenanceRooms,
        int ArrivalsToday,
        int DeparturesToday,
        int InHouseCount,
        int PendingRequestsCount,
        int MonthReservationsCount,
        decimal MonthRevenue,
        decimal OutstandingBalances);

    public record RoomTypeRevenueItem(
        string RoomTypeName,
        int Bookings,
        int Nights,
        decimal Revenue);
}

