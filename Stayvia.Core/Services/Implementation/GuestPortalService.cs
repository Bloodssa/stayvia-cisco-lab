using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class GuestPortalService : IGuestPortalService
    {
        private readonly IStayRepository _stayRepo;
        private readonly IStayService _stayService;
        private readonly IRoomRepository _roomRepo;
        private readonly IRoomTypeRepository _roomTypeRepo;
        private readonly IRoomImageRepository _roomImageRepo;
        private readonly IReservationServiceLineRepository _lineRepo;
        private readonly IPaymentRepository _paymentRepo;
        private readonly ISeasonalRateRepository _seasonalRateRepo;
        private readonly IPricingService _pricingService;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _timeProvider;

        public GuestPortalService(
            IStayRepository stayRepo,
            IStayService stayService,
            IRoomRepository roomRepo,
            IRoomTypeRepository roomTypeRepo,
            IRoomImageRepository roomImageRepo,
            IReservationServiceLineRepository lineRepo,
            IPaymentRepository paymentRepo,
            ISeasonalRateRepository seasonalRateRepo,
            IPricingService pricingService,
            ICurrentUser currentUser,
            TimeProvider timeProvider)
        {
            _stayRepo = stayRepo;
            _stayService = stayService;
            _roomRepo = roomRepo;
            _roomTypeRepo = roomTypeRepo;
            _roomImageRepo = roomImageRepo;
            _lineRepo = lineRepo;
            _paymentRepo = paymentRepo;
            _seasonalRateRepo = seasonalRateRepo;
            _pricingService = pricingService;
            _currentUser = currentUser;
            _timeProvider = timeProvider;
        }

        public async Task<ServiceResult<GuestOverviewDto>> GetOverviewAsync()
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestOverviewDto>.Fail("Only guests can view this page.");

            try
            {
                var staysTask = _stayRepo.GetByUserAsync(user.UserId);
                var roomsTask = _roomRepo.GetAllAsync();
                await Task.WhenAll(staysTask, roomsTask);

                var stays = staysTask.Result;
                var roomsById = roomsTask.Result.ToDictionary(r => r.RoomId);
                var today = HotelTime.Today(_timeProvider);

                var currentRow = stays
                    .Where(s => s.Status == ReservationStatuses.CheckedIn
                             && s.CheckInDate <= today && today <= s.CheckOutDate)
                    .OrderBy(s => s.CheckOutDate)
                    .FirstOrDefault()
                    ?? stays
                        .Where(s => s.Status == ReservationStatuses.CheckedIn)
                        .OrderBy(s => s.CheckOutDate)
                        .FirstOrDefault();

                GuestCurrentStayDto? currentStay = null;
                if (currentRow is not null)
                {
                    roomsById.TryGetValue(currentRow.RoomId, out var rm);
                    var lines = await _lineRepo.GetByReservationAsync(currentRow.ReservationId);
                    int approvedCount = lines.Count(l => l.Status == ServiceRequestStatuses.Approved);
                    int nightsLeft = Math.Max(0, currentRow.CheckOutDate.DayNumber - today.DayNumber);

                    currentStay = new GuestCurrentStayDto(
                        ReservationId: currentRow.ReservationId,
                        RoomId: currentRow.RoomId,
                        RoomNumber: currentRow.RoomNumber,
                        FloorNumber: rm?.FloorNumber ?? 1,
                        RoomTypeId: currentRow.RoomTypeId,
                        RoomTypeName: currentRow.RoomTypeName,
                        PrimaryPhoto: rm?.PrimaryImagePath,
                        CheckInDate: currentRow.CheckInDate,
                        CheckOutDate: currentRow.CheckOutDate,
                        Nights: currentRow.Nights,
                        NightsLeft: nightsLeft,
                        Balance: Math.Max(0m, currentRow.Balance),
                        ApprovedAddOnsCount: approvedCount,
                        GrandTotal: currentRow.GrandTotal);
                }

                var nextRow = stays
                    .Where(s => s.Status == ReservationStatuses.Confirmed && s.CheckInDate >= today)
                    .OrderBy(s => s.CheckInDate)
                    .FirstOrDefault();

                GuestNextStayDto? nextStay = null;
                if (nextRow is not null)
                {
                    roomsById.TryGetValue(nextRow.RoomId, out var rm);
                    int daysUntil = Math.Max(0, nextRow.CheckInDate.DayNumber - today.DayNumber);

                    nextStay = new GuestNextStayDto(
                        ReservationId: nextRow.ReservationId,
                        RoomId: nextRow.RoomId,
                        RoomNumber: nextRow.RoomNumber,
                        FloorNumber: rm?.FloorNumber ?? 1,
                        RoomTypeId: nextRow.RoomTypeId,
                        RoomTypeName: nextRow.RoomTypeName,
                        PrimaryPhoto: rm?.PrimaryImagePath,
                        CheckInDate: nextRow.CheckInDate,
                        CheckOutDate: nextRow.CheckOutDate,
                        Nights: nextRow.Nights,
                        DaysUntilCheckIn: daysUntil,
                        Balance: Math.Max(0m, nextRow.Balance),
                        GrandTotal: nextRow.GrandTotal);
                }

                var pending = stays
                    .Where(s => s.Status == ReservationStatuses.Pending)
                    .OrderByDescending(s => s.DateBooked)
                    .Take(3)
                    .Select(s =>
                    {
                        roomsById.TryGetValue(s.RoomId, out var rm);
                        return new GuestPendingRequestDto(
                            s.ReservationId,
                            s.RoomTypeName,
                            s.RoomNumber,
                            rm?.PrimaryImagePath,
                            s.CheckInDate,
                            s.CheckOutDate,
                            s.Nights,
                            s.DateBooked,
                            s.GrandTotal);
                    })
                    .ToList();

                var recentServices = new List<GuestRecentServiceDto>();
                var activeOrRecentStays = stays
                    .Where(s => s.Status != ReservationStatuses.Cancelled)
                    .OrderByDescending(s => s.DateBooked)
                    .Take(8);

                foreach (var st in activeOrRecentStays)
                {
                    var lines = await _lineRepo.GetByReservationAsync(st.ReservationId);
                    foreach (var l in lines)
                    {
                        recentServices.Add(new GuestRecentServiceDto(
                            l.ReservationServiceId,
                            l.ReservationId,
                            st.RoomNumber,
                            l.ServiceName,
                            l.Quantity,
                            l.Subtotal,
                            l.Status,
                            l.RequestedAt));
                    }
                }

                var recentTop5 = recentServices
                    .OrderByDescending(x => x.RequestedAt)
                    .Take(5)
                    .ToList();

                decimal outstanding = stays
                    .Where(s => s.Status is ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn)
                    .Sum(s => Math.Max(0m, s.Balance));

                int upcomingCount = stays.Count(s =>
                    s.Status == ReservationStatuses.Pending
                    || (s.Status == ReservationStatuses.Confirmed && s.CheckOutDate >= today));

                int pastCount = stays.Count(s => s.Status == ReservationStatuses.CheckedOut);

                return ServiceResult<GuestOverviewDto>.Ok(new GuestOverviewDto(
                    CurrentStay: currentStay,
                    NextStay: nextStay,
                    PendingRequests: pending,
                    RecentServiceRequests: recentTop5,
                    OutstandingBalance: outstanding,
                    UpcomingCount: upcomingCount,
                    PastCount: pastCount,
                    HasAnyStay: stays.Count > 0));
            }
            catch
            {
                return ServiceResult<GuestOverviewDto>.Fail("Unable to load your stay overview right now.");
            }
        }

        public async Task<ServiceResult<GuestBookingsPageDto>> GetBookingsAsync(string? tab, int page = 1, int pageSize = 10)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestBookingsPageDto>.Fail("Only guests can view bookings.");

            try
            {
                var staysTask = _stayRepo.GetByUserAsync(user.UserId);
                var roomsTask = _roomRepo.GetAllAsync();
                await Task.WhenAll(staysTask, roomsTask);

                var stays = staysTask.Result;
                var roomsById = roomsTask.Result.ToDictionary(r => r.RoomId);
                var today = HotelTime.Today(_timeProvider);

                var upcoming = stays.Where(s =>
                    s.Status == ReservationStatuses.Pending
                    || (s.Status == ReservationStatuses.Confirmed && s.CheckOutDate >= today)).ToList();
                var current = stays.Where(s => s.Status == ReservationStatuses.CheckedIn).ToList();
                var past = stays.Where(s => s.Status == ReservationStatuses.CheckedOut).ToList();
                var cancelled = stays.Where(s => s.Status == ReservationStatuses.Cancelled).ToList();

                string activeTab = tab?.Trim().ToLowerInvariant() switch
                {
                    "upcoming" => "upcoming",
                    "current" => "current",
                    "past" => "past",
                    "cancelled" => "cancelled",
                    _ => current.Count > 0 ? "current" : "upcoming"
                };

                var selected = activeTab switch
                {
                    "current" => current.OrderBy(s => s.CheckOutDate).ToList(),
                    "past" => past.OrderByDescending(s => s.CheckOutDate).ToList(),
                    "cancelled" => cancelled.OrderByDescending(s => s.DateBooked).ToList(),
                    _ => upcoming.OrderBy(s => s.CheckInDate).ToList()
                };

                int safePage = Math.Max(1, page);
                int safeSize = Math.Clamp(pageSize, 1, 50);
                var slice = selected
                    .Skip((safePage - 1) * safeSize)
                    .Take(safeSize)
                    .Select(s =>
                    {
                        roomsById.TryGetValue(s.RoomId, out var rm);
                        return new GuestBookingCardDto(
                            s.ReservationId,
                            s.RoomId,
                            s.RoomTypeName,
                            s.RoomNumber,
                            rm?.PrimaryImagePath,
                            s.CheckInDate,
                            s.CheckOutDate,
                            s.Nights,
                            s.NumGuests,
                            s.Status,
                            s.GrandTotal,
                            Math.Max(0m, s.Balance),
                            s.DateBooked);
                    })
                    .ToList();

                var paged = new PagedResult<GuestBookingCardDto>(slice, selected.Count, safePage, safeSize);

                return ServiceResult<GuestBookingsPageDto>.Ok(new GuestBookingsPageDto(
                    Page: paged,
                    ActiveTab: activeTab,
                    UpcomingCount: upcoming.Count,
                    CurrentCount: current.Count,
                    PastCount: past.Count,
                    CancelledCount: cancelled.Count));
            }
            catch
            {
                return ServiceResult<GuestBookingsPageDto>.Fail("Unable to load your bookings right now.");
            }
        }

        public async Task<ServiceResult<GuestBookingDetailsDto>> GetBookingDetailsAsync(long reservationId)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestBookingDetailsDto>.Fail("Reservation not found.");

            var billRes = await _stayService.GetBillAsync(reservationId);
            if (!billRes.Success || billRes.Value is null)
                return ServiceResult<GuestBookingDetailsDto>.Fail(billRes.Error ?? "Reservation not found.");

            var bill = billRes.Value;
            var r = bill.Reservation;

            try
            {
                var rooms = await _roomRepo.GetAllAsync();
                var room = rooms.FirstOrDefault(x => x.RoomId == r.RoomId);
                var roomType = await _roomTypeRepo.GetByIdAsync(r.RoomTypeId);
                var images = await _roomImageRepo.GetByRoomIdAsync(r.RoomId);
                var photos = images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.RoomImageId)
                    .ToList();

                var today = HotelTime.Today(_timeProvider);
                bool canCancel = r.Status is ReservationStatuses.Pending or ReservationStatuses.Confirmed
                              && today < r.CheckInDate;
                bool canRequestService = r.Status is ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn;

                var serviceItems = bill.AddOns
                    .Select(a => new GuestServiceRequestItemDto(
                        a,
                        CanCancel: a.Status == ServiceRequestStatuses.Pending))
                    .ToList();

                return ServiceResult<GuestBookingDetailsDto>.Ok(new GuestBookingDetailsDto(
                    Bill: bill,
                    Room: room,
                    RoomType: roomType,
                    Photos: photos,
                    ServiceRequests: serviceItems,
                    CanCancel: canCancel,
                    CanRequestService: canRequestService));
            }
            catch
            {
                return ServiceResult<GuestBookingDetailsDto>.Fail("Unable to load booking details right now.");
            }
        }

        public async Task<ServiceResult<GuestTransactionHistoryDto>> GetTransactionHistoryAsync(DateOnly? from, DateOnly? to)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestTransactionHistoryDto>.Fail("Only guests can view transaction history.");

            try
            {
                var stays = await _stayRepo.GetByUserAsync(user.UserId);

                var filtered = stays.Where(s =>
                    (!from.HasValue || s.CheckInDate >= from.Value)
                    && (!to.HasValue || s.CheckInDate <= to.Value))
                    .OrderByDescending(s => s.CheckInDate)
                    .ThenByDescending(s => s.ReservationId)
                    .ToList();

                var list = new List<GuestTransactionStayDto>(filtered.Count);
                foreach (var st in filtered)
                {
                    var linesTask = _lineRepo.GetByReservationAsync(st.ReservationId);
                    var payTask = _paymentRepo.GetByReservationIdAsync(st.ReservationId);
                    await Task.WhenAll(linesTask, payTask);

                    var approvedServices = linesTask.Result
                        .Where(l => l.Status == ServiceRequestStatuses.Approved)
                        .OrderBy(l => l.RequestedAt)
                        .ToList();

                    list.Add(new GuestTransactionStayDto(
                        Stay: st,
                        ApprovedServices: approvedServices,
                        Payments: payTask.Result));
                }

                var nonCancelled = filtered.Where(s => s.Status != ReservationStatuses.Cancelled).ToList();
                int nightsStayed = nonCancelled.Sum(s => s.Nights);
                decimal totalSpent = nonCancelled.Sum(s => s.GrandTotal);
                decimal totalPaid = filtered.Sum(s => s.AmountPaid);

                return ServiceResult<GuestTransactionHistoryDto>.Ok(new GuestTransactionHistoryDto(
                    Stays: list,
                    StaysCount: filtered.Count,
                    NightsStayed: nightsStayed,
                    TotalSpent: totalSpent,
                    TotalPaid: totalPaid));
            }
            catch
            {
                return ServiceResult<GuestTransactionHistoryDto>.Fail("Unable to load transaction history right now.");
            }
        }

        public async Task<ServiceResult<GuestRoomBrowseResultDto>> SearchRoomsForGuestAsync(
            DateOnly? checkIn, DateOnly? checkOut, int? guests, long? roomTypeId, string? sort)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestRoomBrowseResultDto>.Fail("Only guests can browse guest rooms.");

            try
            {
                var typesTask = _roomTypeRepo.GetAllAsync();
                var roomsTask = _roomRepo.GetAllAsync();
                var staysTask = _stayRepo.GetByUserAsync(user.UserId);
                await Task.WhenAll(typesTask, roomsTask, staysTask);

                var roomTypes = typesTask.Result;
                IEnumerable<RoomListItem> rooms = roomsTask.Result;
                var today = HotelTime.Today(_timeProvider);

                bool hasValidDates = checkIn.HasValue && checkOut.HasValue
                    && checkIn.Value >= today && checkOut.Value > checkIn.Value;

                ReservationRowDto? overlap = null;
                if (hasValidDates)
                {
                    var unavailableIds = (await _stayRepo.GetUnavailableRoomIdsAsync(checkIn!.Value, checkOut!.Value)).ToHashSet();
                    rooms = rooms.Where(r => !unavailableIds.Contains(r.RoomId) && r.Status != RoomStatuses.Maintenance);

                    overlap = staysTask.Result.FirstOrDefault(r =>
                        r.Status is ReservationStatuses.Pending or ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn
                        && r.CheckInDate < checkOut.Value
                        && r.CheckOutDate > checkIn.Value);
                }

                if (guests.HasValue)
                    rooms = rooms.Where(r => r.MaxOccupancy >= guests.Value);

                var availableBeforeType = rooms.ToList();
                var typeCounts = roomTypes.ToDictionary(
                    rt => rt.RoomTypeId,
                    rt => availableBeforeType.Count(r => r.RoomTypeId == rt.RoomTypeId));

                if (roomTypeId.HasValue)
                    rooms = availableBeforeType.Where(r => r.RoomTypeId == roomTypeId.Value);
                else
                    rooms = availableBeforeType;

                var filteredList = rooms.ToList();
                var quotesByType = new Dictionary<long, StayQuote?>();
                if (hasValidDates)
                {
                    foreach (var grp in filteredList.GroupBy(r => r.RoomTypeId))
                    {
                        var q = await _pricingService.QuoteAsync(grp.Key, checkIn!.Value, checkOut!.Value);
                        quotesByType[grp.Key] = q.Success ? q.Value : null;
                    }
                }

                var items = new List<GuestRoomSearchItemDto>(filteredList.Count);
                foreach (var r in filteredList)
                {
                    var imgs = (await _roomImageRepo.GetByRoomIdAsync(r.RoomId))
                        .OrderByDescending(i => i.IsPrimary)
                        .ThenBy(i => i.RoomImageId)
                        .ToList();
                    quotesByType.TryGetValue(r.RoomTypeId, out var q);
                    items.Add(new GuestRoomSearchItemDto(r, imgs, q));
                }

                items = sort switch
                {
                    "price-asc" => items.OrderBy(x => x.Quote?.RoomSubtotal ?? Math.Min(x.Room.BaseWeekDayRate, x.Room.BaseWeekEndRate)).ThenBy(x => x.Room.RoomNumber).ToList(),
                    "price-desc" => items.OrderByDescending(x => x.Quote?.RoomSubtotal ?? Math.Min(x.Room.BaseWeekDayRate, x.Room.BaseWeekEndRate)).ThenBy(x => x.Room.RoomNumber).ToList(),
                    "guests-desc" => items.OrderByDescending(x => x.Room.MaxOccupancy).ThenBy(x => x.Room.RoomNumber).ToList(),
                    _ => items.OrderBy(x => x.Room.RoomNumber).ToList()
                };

                return ServiceResult<GuestRoomBrowseResultDto>.Ok(new GuestRoomBrowseResultDto(
                    RoomTypes: roomTypes,
                    Rooms: items,
                    RoomTypeCounts: typeCounts,
                    OwnStayOverlap: overlap));
            }
            catch
            {
                return ServiceResult<GuestRoomBrowseResultDto>.Fail("Unable to load available rooms right now.");
            }
        }

        public async Task<ServiceResult<GuestRoomDetailDto>> GetRoomForGuestAsync(
            long roomId, DateOnly? checkIn, DateOnly? checkOut, int? guests)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<GuestRoomDetailDto>.Fail("Only guests can view this room.");

            try
            {
                var room = await _roomRepo.GetByIdAsync(roomId);
                if (room is null)
                    return ServiceResult<GuestRoomDetailDto>.Fail("Room not found.");

                var roomType = await _roomTypeRepo.GetByIdAsync(room.RoomTypeId);
                if (roomType is null)
                    return ServiceResult<GuestRoomDetailDto>.Fail("Room type not found.");

                var today = HotelTime.Today(_timeProvider);
                var imagesTask = _roomImageRepo.GetByRoomIdAsync(roomId);
                var seasonsTask = _seasonalRateRepo.GetAllAsync(room.RoomTypeId, today);
                var staysTask = _stayRepo.GetByUserAsync(user.UserId);
                await Task.WhenAll(imagesTask, seasonsTask, staysTask);

                var images = imagesTask.Result
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.RoomImageId)
                    .ToList();

                var scheduledSeasons = seasonsTask.Result
                    .Where(s => s.Status is SeasonStatus.Active or SeasonStatus.Upcoming)
                    .OrderBy(s => s.StartDate)
                    .ToList();

                StayQuoteResult? quoteResult = null;
                ReservationRowDto? overlap = null;
                if (checkIn.HasValue && checkOut.HasValue)
                {
                    var q = await _stayService.QuoteAsync(roomId, checkIn.Value, checkOut.Value, Math.Max(1, guests ?? 2));
                    if (q.Success) quoteResult = q.Value;

                    overlap = staysTask.Result.FirstOrDefault(r =>
                        r.Status is ReservationStatuses.Pending or ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn
                        && r.CheckInDate < checkOut.Value
                        && r.CheckOutDate > checkIn.Value);
                }

                return ServiceResult<GuestRoomDetailDto>.Ok(new GuestRoomDetailDto(
                    Room: room,
                    RoomType: roomType,
                    Images: images,
                    ScheduledSeasons: scheduledSeasons,
                    QuoteResult: quoteResult,
                    OwnStayOverlap: overlap));
            }
            catch
            {
                return ServiceResult<GuestRoomDetailDto>.Fail("Unable to load room details right now.");
            }
        }
    }
}

