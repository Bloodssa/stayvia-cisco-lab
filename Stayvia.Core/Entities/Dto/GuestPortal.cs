namespace db1.Entities.Dto
{
    public record GuestCurrentStayDto(
        long ReservationId,
        long RoomId,
        string RoomNumber,
        short FloorNumber,
        long RoomTypeId,
        string RoomTypeName,
        string? PrimaryPhoto,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int Nights,
        int NightsLeft,
        decimal Balance,
        int ApprovedAddOnsCount,
        decimal GrandTotal);

    public record GuestNextStayDto(
        long ReservationId,
        long RoomId,
        string RoomNumber,
        short FloorNumber,
        long RoomTypeId,
        string RoomTypeName,
        string? PrimaryPhoto,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int Nights,
        int DaysUntilCheckIn,
        decimal Balance,
        decimal GrandTotal);

    public record GuestPendingRequestDto(
        long ReservationId,
        string RoomTypeName,
        string RoomNumber,
        string? PrimaryPhoto,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int Nights,
        DateTime DateBooked,
        decimal GrandTotal);

    public record GuestRecentServiceDto(
        long ReservationServiceId,
        long ReservationId,
        string RoomNumber,
        string ServiceName,
        int Quantity,
        decimal Subtotal,
        string Status,
        DateTime RequestedAt);

    public record GuestOverviewDto(
        GuestCurrentStayDto? CurrentStay,
        GuestNextStayDto? NextStay,
        IReadOnlyList<GuestPendingRequestDto> PendingRequests,
        IReadOnlyList<GuestRecentServiceDto> RecentServiceRequests,
        decimal OutstandingBalance,
        int UpcomingCount,
        int PastCount,
        bool HasAnyStay);

    public record GuestBookingCardDto(
        long ReservationId,
        long RoomId,
        string RoomTypeName,
        string RoomNumber,
        string? PrimaryPhoto,
        DateOnly CheckInDate,
        DateOnly CheckOutDate,
        int Nights,
        int NumGuests,
        string Status,
        decimal GrandTotal,
        decimal Balance,
        DateTime DateBooked);

    public record GuestBookingsPageDto(
        PagedResult<GuestBookingCardDto> Page,
        string ActiveTab,
        int UpcomingCount,
        int CurrentCount,
        int PastCount,
        int CancelledCount);

    public record GuestServiceRequestItemDto(
        ReservationServiceLineDto Line,
        bool CanCancel);

    public record GuestBookingDetailsDto(
        ReservationBill Bill,
        RoomListItem? Room,
        RoomType? RoomType,
        IReadOnlyList<RoomImage> Photos,
        IReadOnlyList<GuestServiceRequestItemDto> ServiceRequests,
        bool CanCancel,
        bool CanRequestService);

    public record GuestRoomSearchItemDto(
        RoomListItem Room,
        IReadOnlyList<RoomImage> Images,
        StayQuote? Quote);

    public record GuestRoomBrowseResultDto(
        IReadOnlyList<RoomType> RoomTypes,
        IReadOnlyList<GuestRoomSearchItemDto> Rooms,
        IReadOnlyDictionary<long, int> RoomTypeCounts,
        ReservationRowDto? OwnStayOverlap);

    public record GuestRoomDetailDto(
        Room Room,
        RoomType RoomType,
        IReadOnlyList<RoomImage> Images,
        IReadOnlyList<SeasonalRateListItem> ScheduledSeasons,
        StayQuoteResult? QuoteResult,
        ReservationRowDto? OwnStayOverlap);

    public record GuestTransactionStayDto(
        ReservationRowDto Stay,
        IReadOnlyList<ReservationServiceLineDto> ApprovedServices,
        IReadOnlyList<PaymentListItem> Payments);

    public record GuestTransactionHistoryDto(
        IReadOnlyList<GuestTransactionStayDto> Stays,
        int StaysCount,
        int NightsStayed,
        decimal TotalSpent,
        decimal TotalPaid);

    public record GuestProfileDto(
        long UserId,
        string FirstName,
        string LastName,
        string FullName,
        string Username,
        string Email,
        string ContactNumber,
        Address? Address,
        string SignInMethod,
        bool IsGoogleLinked,
        bool HasPassword,
        string Role);

    public record UpdateProfileRequest(
        string FirstName,
        string LastName,
        string Email,
        string ContactNumber,
        AddressInput Address);

    public record ChangePasswordRequest(
        string CurrentPassword,
        string NewPassword,
        string ConfirmPassword);

    public record SetPasswordRequest(
        string NewPassword,
        string ConfirmPassword);

    public record CompleteProfileRequest(
        string FirstName,
        string LastName,
        string ContactNumber,
        AddressInput Address,
        string? NewPassword = null,
        string? ConfirmPassword = null);

    public record LinkGoogleRequest(
        string GoogleId,
        string GoogleEmail);

    public record ActiveCheckInDto(
        long ReservationId,
        string RoomNumber,
        DateOnly CheckOutDate);
}

