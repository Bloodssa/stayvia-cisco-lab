using System.Globalization;
using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class StayService : IStayService
    {
        private static readonly CultureInfo PhCulture = CultureInfo.GetCultureInfo("en-PH");

        private readonly ISqlConnectionFactory _factory;
        private readonly IStayRepository _stayRepo;
        private readonly IRoomRepository _roomRepo;
        private readonly IRoomTypeRepository _roomTypeRepo;
        private readonly IHotelServiceRepository _serviceRepo;
        private readonly IReservationServiceLineRepository _lineRepo;
        private readonly IPaymentRepository _paymentRepo;
        private readonly IUserRepository _userRepo;
        private readonly IPricingService _pricingService;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _timeProvider;

        public StayService(
            ISqlConnectionFactory factory,
            IStayRepository stayRepo,
            IRoomRepository roomRepo,
            IRoomTypeRepository roomTypeRepo,
            IHotelServiceRepository serviceRepo,
            IReservationServiceLineRepository lineRepo,
            IPaymentRepository paymentRepo,
            IUserRepository userRepo,
            IPricingService pricingService,
            ICurrentUser currentUser,
            TimeProvider timeProvider)
        {
            _factory = factory;
            _stayRepo = stayRepo;
            _roomRepo = roomRepo;
            _roomTypeRepo = roomTypeRepo;
            _serviceRepo = serviceRepo;
            _lineRepo = lineRepo;
            _paymentRepo = paymentRepo;
            _userRepo = userRepo;
            _pricingService = pricingService;
            _currentUser = currentUser;
            _timeProvider = timeProvider;
        }

        public async Task<ServiceResult<PagedResult<ReservationRowDto>>> SearchAsync(ReservationQuery query)
        {
            if (!IsStaff())
                return ServiceResult<PagedResult<ReservationRowDto>>.Fail("Only staff members can view reservations.");

            try
            {
                return ServiceResult<PagedResult<ReservationRowDto>>.Ok(await _stayRepo.SearchAsync(query));
            }
            catch
            {
                return ServiceResult<PagedResult<ReservationRowDto>>.Fail("Unable to load reservations right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetMyBookingsAsync(string? status = null)
        {
            var user = _currentUser.User;
            if (user is null)
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Please log in to view your bookings.");

            try
            {
                var list = await _stayRepo.GetByUserAsync(user.UserId, status);
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load your bookings right now.");
            }
        }

        public async Task<ServiceResult<ReservationBill>> GetBillAsync(long reservationId)
        {
            var user = _currentUser.User;
            if (user is null)
                return ServiceResult<ReservationBill>.Fail("Please log in to view this reservation.");

            if (reservationId <= 0)
                return ServiceResult<ReservationBill>.Fail("Reservation not found.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<ReservationBill>.Fail("Reservation not found.");

                if (!IsStaff() && res.UserId != user.UserId)
                    return ServiceResult<ReservationBill>.Fail("Reservation not found.");

                var quoteRes = await _pricingService.QuoteAsync(res.RoomTypeId, res.CheckInDate, res.CheckOutDate);
                var nights = quoteRes.Success && quoteRes.Value is not null ? quoteRes.Value.Nights : [];
                var addOns = await _lineRepo.GetByReservationAsync(reservationId);
                var payments = await _paymentRepo.GetByReservationIdAsync(reservationId);

                return ServiceResult<ReservationBill>.Ok(new ReservationBill(
                    res,
                    nights,
                    addOns,
                    payments,
                    res.RoomCharges,
                    res.ApprovedAddOns,
                    res.GrandTotal,
                    res.AmountPaid));
            }
            catch
            {
                return ServiceResult<ReservationBill>.Fail("Unable to load reservation statement right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetArrivalsAsync(DateOnly from, DateOnly to)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view arrivals.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetArrivalsAsync(from, to));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load arrivals right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetDeparturesAsync(DateOnly from, DateOnly to)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view departures.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetDeparturesAsync(from, to));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load departures right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetArrivalsAsync(DateOnly date, bool includeCompleted)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view arrivals.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetArrivalsAsync(date, includeCompleted));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load arrivals right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetDeparturesAsync(DateOnly date, bool includeCompleted)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view departures.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetDeparturesAsync(date, includeCompleted));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load departures right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOverdueArrivalsAsync(DateOnly today)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view arrivals.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetOverdueArrivalsAsync(today));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load overdue arrivals right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOverdueDeparturesAsync(DateOnly today)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view departures.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetOverdueDeparturesAsync(today));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load overdue departures right now.");
            }
        }

        public async Task<ServiceResult<int>> CountPendingArrivalsAsync(DateOnly date)
        {
            if (!IsStaff())
                return ServiceResult<int>.Fail("Only staff members can view arrivals.");

            try
            {
                return ServiceResult<int>.Ok(await _stayRepo.CountPendingArrivalsAsync(date));
            }
            catch
            {
                return ServiceResult<int>.Fail("Unable to count pending arrivals right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetOccupiedOnDateAsync(DateOnly date)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view occupancy.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetOccupiedOnDateAsync(date));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load occupancy right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationRowDto>>> GetRecentAsync(int count = 5)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Only staff members can view recent reservations.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Ok(await _stayRepo.GetRecentAsync(count));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationRowDto>>.Fail("Unable to load recent reservations right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyDictionary<string, int>>> GetStatusCountsAsync()
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyDictionary<string, int>>.Fail("Only staff members can view counts.");

            try
            {
                return ServiceResult<IReadOnlyDictionary<string, int>>.Ok(await _stayRepo.GetStatusCountsAsync());
            }
            catch
            {
                return ServiceResult<IReadOnlyDictionary<string, int>>.Fail("Unable to load counts right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<long>>> GetUnavailableRoomIdsAsync(DateOnly checkIn, DateOnly checkOut, long? excludeReservationId = null)
        {
            try
            {
                return ServiceResult<IReadOnlyList<long>>.Ok(await _stayRepo.GetUnavailableRoomIdsAsync(checkIn, checkOut, excludeReservationId));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<long>>.Fail("Unable to check room availability right now.");
            }
        }

        public async Task<ServiceResult<DashboardStatsDto>> GetDashboardStatsAsync()
        {
            if (!IsStaff())
                return ServiceResult<DashboardStatsDto>.Fail("Only staff members can view dashboard stats.");

            try
            {
                var today = HotelTime.Today(_timeProvider);
                var monthStart = new DateOnly(today.Year, today.Month, 1);
                var nextMonthStart = monthStart.AddMonths(1);
                return ServiceResult<DashboardStatsDto>.Ok(await _stayRepo.GetDashboardStatsAsync(today, monthStart, nextMonthStart));
            }
            catch
            {
                return ServiceResult<DashboardStatsDto>.Fail("Unable to load dashboard stats right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>> GetRevenueByRoomTypeAsync(DateOnly? from, DateOnly? to)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>.Fail("Only staff members can view revenue reports.");

            try
            {
                return ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>.Ok(await _stayRepo.GetRevenueByRoomTypeAsync(from, to));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<RoomTypeRevenueItem>>.Fail("Unable to load revenue report right now.");
            }
        }

        public async Task<ServiceResult<StayQuoteResult>> QuoteAsync(
            long roomId,
            DateOnly checkIn,
            DateOnly checkOut,
            int numGuests,
            IReadOnlyList<(long ServiceId, int Quantity)>? addOns = null,
            long? excludeReservationId = null)
        {
            try
            {
                var rooms = await _roomRepo.GetAllAsync();
                var room = rooms.FirstOrDefault(r => r.RoomId == roomId);
                if (room is null)
                    return ServiceResult<StayQuoteResult>.Fail("Room not found.");

                var roomType = await _roomTypeRepo.GetByIdAsync(room.RoomTypeId);
                if (roomType is null)
                    return ServiceResult<StayQuoteResult>.Fail("Room type not found.");

                var quoteRes = await _pricingService.QuoteAsync(roomType.RoomTypeId, checkIn, checkOut, addOns);
                if (!quoteRes.Success || quoteRes.Value is null)
                    return ServiceResult<StayQuoteResult>.Fail(quoteRes.Error ?? "Could not calculate stay quote.");

                var today = HotelTime.Today(_timeProvider);
                string? unavailableReason = ValidateDatesAndGuests(checkIn, checkOut, numGuests, room, roomType, today);

                if (unavailableReason is null)
                {
                    var unavailableIds = await _stayRepo.GetUnavailableRoomIdsAsync(checkIn, checkOut, excludeReservationId);
                    if (unavailableIds.Contains(roomId))
                        unavailableReason = $"Room {room.RoomNumber} is already reserved for {FormatDate(checkIn)} – {FormatDate(checkOut)}.";
                }

                return ServiceResult<StayQuoteResult>.Ok(new StayQuoteResult(
                    IsAvailable: unavailableReason is null,
                    UnavailableReason: unavailableReason,
                    Quote: quoteRes.Value,
                    Room: room,
                    RoomType: roomType));
            }
            catch
            {
                return ServiceResult<StayQuoteResult>.Fail("Unable to calculate quote right now.");
            }
        }

        public async Task<ServiceResult<ActiveCheckInDto?>> GetActiveCheckInAsync(long? userId = null)
        {
            long? targetUserId = userId ?? _currentUser.User?.UserId;
            if (!targetUserId.HasValue || targetUserId.Value <= 0)
                return ServiceResult<ActiveCheckInDto?>.Ok(null);

            try
            {
                var stays = await _stayRepo.GetByUserAsync(targetUserId.Value, ReservationStatuses.CheckedIn);
                var active = stays
                    .OrderByDescending(s => s.CheckInDate)
                    .FirstOrDefault();

                return ServiceResult<ActiveCheckInDto?>.Ok(
                    active is null
                        ? null
                        : new ActiveCheckInDto(active.ReservationId, active.RoomNumber, active.CheckOutDate));
            }
            catch
            {
                return ServiceResult<ActiveCheckInDto?>.Fail("Unable to check active stay status right now.");
            }
        }

        public async Task<ServiceResult<long>> RequestAsync(GuestReservationRequest request)
        {
            var user = _currentUser.User;
            if (user is null || user.Role != UserRoles.Guest)
                return ServiceResult<long>.Fail("Only guests can submit online reservation requests.");

            string? notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            if (notes is not null && notes.Length > 500)
                return ServiceResult<long>.Fail("Notes must be 500 characters or fewer.");

            try
            {
                var rooms = await _roomRepo.GetAllAsync();
                var room = rooms.FirstOrDefault(r => r.RoomId == request.RoomId);
                if (room is null)
                    return ServiceResult<long>.Fail("Please choose a valid room.");

                var roomType = await _roomTypeRepo.GetByIdAsync(room.RoomTypeId);
                if (roomType is null)
                    return ServiceResult<long>.Fail("Please choose a valid room type.");

                var today = HotelTime.Today(_timeProvider);
                string? validationError = ValidateDatesAndGuests(request.CheckInDate, request.CheckOutDate, request.NumGuests, room, roomType, today);
                if (validationError is not null)
                    return ServiceResult<long>.Fail(validationError);

                var addOnError = ValidateAddOnQuantities(request.AddOns);
                if (addOnError is not null)
                    return ServiceResult<long>.Fail(addOnError);

                // Guest booking limits: block if currently checked in; max 3 pending requests; no silent overlap
                var existing = await _stayRepo.GetByUserAsync(user.UserId);
                var activeCheckIn = existing.FirstOrDefault(r => r.Status == ReservationStatuses.CheckedIn);
                if (activeCheckIn is not null)
                {
                    return ServiceResult<long>.Fail(
                        $"You're currently checked in to Room {activeCheckIn.RoomNumber} until {activeCheckIn.CheckOutDate.ToString("MMM d, yyyy", PhCulture)}. You can book another stay after you check out, or ask the front desk to extend your stay.");
                }

                int pendingCount = existing.Count(r => r.Status == ReservationStatuses.Pending);
                if (pendingCount >= 3)
                    return ServiceResult<long>.Fail("You already have 3 requests waiting for confirmation.");

                if (!request.AllowOverlap)
                {
                    var overlapping = existing.FirstOrDefault(r =>
                        r.Status is ReservationStatuses.Pending or ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn
                        && r.CheckInDate < request.CheckOutDate
                        && r.CheckOutDate > request.CheckInDate);

                    if (overlapping is not null)
                        return ServiceResult<long>.Fail($"You already have a stay on these dates (Reservation #{overlapping.ReservationId}).");
                }

                var quoteRes = await _pricingService.QuoteAsync(roomType.RoomTypeId, request.CheckInDate, request.CheckOutDate);
                if (!quoteRes.Success || quoteRes.Value is null)
                    return ServiceResult<long>.Fail("Could not calculate room charges.");

                var servicesById = (await _serviceRepo.GetAllAsync()).ToDictionary(s => s.ServiceId);
                var now = HotelTime.Now(_timeProvider);

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    if (await _stayRepo.HasOverlapAsync(room.RoomId, request.CheckInDate, request.CheckOutDate, null, conn, tx))
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<long>.Fail($"Room {room.RoomNumber} is no longer available for those dates.");
                    }

                    long reservationId = await _stayRepo.CreateAsync(new Reservation
                    {
                        UserId = user.UserId,
                        RoomId = room.RoomId,
                        CheckInDate = request.CheckInDate.ToDateTime(TimeOnly.MinValue),
                        CheckOutDate = request.CheckOutDate.ToDateTime(TimeOnly.MinValue),
                        Status = ReservationStatuses.Pending,
                        DateBooked = now,
                        TotalAmount = quoteRes.Value.RoomSubtotal,
                        NumGuests = request.NumGuests,
                        Notes = notes
                    }, conn, tx);

                    foreach (var (svcId, qty) in request.AddOns.Where(a => a.ServiceId > 0 && a.Quantity > 0))
                    {
                        if (!servicesById.TryGetValue(svcId, out var svc))
                        {
                            await tx.RollbackAsync();
                            return ServiceResult<long>.Fail("One of the selected add-on services was not found.");
                        }

                        await _lineRepo.AddAsync(new StayServiceLine
                        {
                            ReservationId = reservationId,
                            ServiceId = svcId,
                            Quantity = qty,
                            Subtotal = svc.Price * qty,
                            Status = ServiceRequestStatuses.Pending,
                            RequestedAt = now
                        }, conn, tx);
                    }

                    await tx.CommitAsync();
                    return ServiceResult<long>.Ok(reservationId);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<long>.Fail("One or more reservation values are invalid.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to submit your reservation request right now. Please try again.");
            }
        }

        public async Task<ServiceResult<long>> CreateWalkInAsync(StaffReservationRequest request)
        {
            if (!IsStaff())
                return ServiceResult<long>.Fail("Only staff members can create walk-in reservations.");

            string? notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            if (notes is not null && notes.Length > 500)
                return ServiceResult<long>.Fail("Notes must be 500 characters or fewer.");

            try
            {
                var guest = await _userRepo.GetByIdAsync(request.GuestUserId);
                if (guest is null || guest.Role != UserRoles.Guest)
                    return ServiceResult<long>.Fail("Please select a valid guest.");

                var rooms = await _roomRepo.GetAllAsync();
                var room = rooms.FirstOrDefault(r => r.RoomId == request.RoomId);
                if (room is null)
                    return ServiceResult<long>.Fail("Please choose a valid room.");

                var roomType = await _roomTypeRepo.GetByIdAsync(room.RoomTypeId);
                if (roomType is null)
                    return ServiceResult<long>.Fail("Please choose a valid room type.");

                var today = HotelTime.Today(_timeProvider);
                string? validationError = ValidateDatesAndGuests(request.CheckInDate, request.CheckOutDate, request.NumGuests, room, roomType, today);
                if (validationError is not null)
                    return ServiceResult<long>.Fail(validationError);

                var addOnError = ValidateAddOnQuantities(request.AddOns);
                if (addOnError is not null)
                    return ServiceResult<long>.Fail(addOnError);

                var quoteRes = await _pricingService.QuoteAsync(roomType.RoomTypeId, request.CheckInDate, request.CheckOutDate, request.AddOns);
                if (!quoteRes.Success || quoteRes.Value is null)
                    return ServiceResult<long>.Fail("Could not calculate reservation pricing.");

                if (request.InitialPaymentAmount is decimal initAmt && initAmt > 0)
                {
                    if (!PaymentTypes.All.Contains(request.InitialPaymentType))
                        return ServiceResult<long>.Fail("Please choose a valid payment type.");
                    if (!PaymentMethods.All.Contains(request.InitialPaymentMethod))
                        return ServiceResult<long>.Fail("Please choose a valid payment method.");
                    if (initAmt > quoteRes.Value.Total)
                        return ServiceResult<long>.Fail($"Initial payment can't exceed the total of {FormatMoney(quoteRes.Value.Total)}.");
                    if (request.InitialPaymentType == PaymentTypes.Final && initAmt != quoteRes.Value.Total)
                        return ServiceResult<long>.Fail($"Final payment must equal {FormatMoney(quoteRes.Value.Total)}.");
                }

                var servicesById = (await _serviceRepo.GetAllAsync()).ToDictionary(s => s.ServiceId);
                var now = HotelTime.Now(_timeProvider);

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    if (await _stayRepo.HasOverlapAsync(room.RoomId, request.CheckInDate, request.CheckOutDate, null, conn, tx))
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<long>.Fail($"Room {room.RoomNumber} is no longer available for those dates.");
                    }

                    long reservationId = await _stayRepo.CreateAsync(new Reservation
                    {
                        UserId = guest.UserId,
                        RoomId = room.RoomId,
                        CheckInDate = request.CheckInDate.ToDateTime(TimeOnly.MinValue),
                        CheckOutDate = request.CheckOutDate.ToDateTime(TimeOnly.MinValue),
                        Status = ReservationStatuses.Confirmed,
                        DateBooked = now,
                        TotalAmount = quoteRes.Value.RoomSubtotal,
                        NumGuests = request.NumGuests,
                        Notes = notes
                    }, conn, tx);

                    foreach (var (svcId, qty) in request.AddOns.Where(a => a.ServiceId > 0 && a.Quantity > 0))
                    {
                        if (!servicesById.TryGetValue(svcId, out var svc))
                        {
                            await tx.RollbackAsync();
                            return ServiceResult<long>.Fail("One of the selected add-on services was not found.");
                        }

                        await _lineRepo.AddAsync(new StayServiceLine
                        {
                            ReservationId = reservationId,
                            ServiceId = svcId,
                            Quantity = qty,
                            Subtotal = svc.Price * qty,
                            Status = ServiceRequestStatuses.Approved,
                            RequestedAt = now
                        }, conn, tx);
                    }

                    if (request.InitialPaymentAmount is decimal deposit && deposit > 0)
                    {
                        await _paymentRepo.AddWithDateAsync(
                            reservationId,
                            request.InitialPaymentType!,
                            request.InitialPaymentMethod!,
                            now,
                            deposit,
                            conn,
                            tx);
                    }

                    await tx.CommitAsync();
                    return ServiceResult<long>.Ok(reservationId);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<long>.Fail("One or more reservation values are invalid.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to create reservation right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> ConfirmAsync(long reservationId)
        {
            if (!IsStaff())
                return ServiceResult<bool>.Fail("Only staff members can confirm reservations.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (res.Status != ReservationStatuses.Pending)
                    return ServiceResult<bool>.Fail("Only pending reservations can be confirmed.");

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    if (await _stayRepo.HasOverlapAsync(res.RoomId, res.CheckInDate, res.CheckOutDate, reservationId, conn, tx))
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<bool>.Fail($"Room {res.RoomNumber} is no longer available for those dates.");
                    }

                    await _stayRepo.UpdateStatusAsync(reservationId, ReservationStatuses.Confirmed, conn, tx);
                    await _lineRepo.BulkUpdatePendingStatusAsync(reservationId, ServiceRequestStatuses.Approved, conn, tx);

                    await tx.CommitAsync();
                    return ServiceResult<bool>.Ok(true);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to confirm reservation right now.");
            }
        }

        public async Task<ServiceResult<string?>> UpdateStayAsync(long reservationId, long roomId, DateOnly checkIn, DateOnly checkOut, int numGuests)
        {
            if (!IsStaff())
                return ServiceResult<string?>.Fail("Only staff members can edit stay details.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<string?>.Fail("Reservation not found.");

                if (res.Status is not (ReservationStatuses.Pending or ReservationStatuses.Confirmed))
                    return ServiceResult<string?>.Fail("Only pending or confirmed reservations can be modified.");

                var rooms = await _roomRepo.GetAllAsync();
                var room = rooms.FirstOrDefault(r => r.RoomId == roomId);
                if (room is null)
                    return ServiceResult<string?>.Fail("Please choose a valid room.");

                var roomType = await _roomTypeRepo.GetByIdAsync(room.RoomTypeId);
                if (roomType is null)
                    return ServiceResult<string?>.Fail("Please choose a valid room type.");

                var today = HotelTime.Today(_timeProvider);
                string? validationError = ValidateDatesAndGuests(checkIn, checkOut, numGuests, room, roomType, today);
                if (validationError is not null)
                    return ServiceResult<string?>.Fail(validationError);

                var quoteRes = await _pricingService.QuoteAsync(roomType.RoomTypeId, checkIn, checkOut);
                if (!quoteRes.Success || quoteRes.Value is null)
                    return ServiceResult<string?>.Fail("Could not recalculate room charges.");

                decimal newRoomCharges = quoteRes.Value.RoomSubtotal;

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    if (await _stayRepo.HasOverlapAsync(roomId, checkIn, checkOut, reservationId, conn, tx))
                    {
                        await tx.RollbackAsync();
                        return ServiceResult<string?>.Fail($"Room {room.RoomNumber} is no longer available for those dates.");
                    }

                    await _stayRepo.UpdateStayAsync(reservationId, roomId, checkIn, checkOut, numGuests, newRoomCharges, conn, tx);
                    decimal paid = await _paymentRepo.SumPaidAsync(reservationId, conn, tx);
                    await tx.CommitAsync();

                    decimal newGrandTotal = newRoomCharges + res.ApprovedAddOns;
                    string? warning = paid > newGrandTotal
                        ? $"Stay updated. Note: {FormatMoney(paid)} was already paid against the new total of {FormatMoney(newGrandTotal)}."
                        : null;

                    return ServiceResult<string?>.Ok(warning);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<string?>.Fail("Unable to update stay details right now.");
            }
        }

        public async Task<ServiceResult<string>> CancelAsync(long reservationId, string? reason = null)
        {
            var user = _currentUser.User;
            if (user is null)
                return ServiceResult<string>.Fail("Please log in to cancel a reservation.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<string>.Fail("Reservation not found.");

                bool staff = IsStaff();
                if (!staff && res.UserId != user.UserId)
                    return ServiceResult<string>.Fail("Reservation not found.");

                if (res.Status is not (ReservationStatuses.Pending or ReservationStatuses.Confirmed))
                    return ServiceResult<string>.Fail("Only pending or confirmed reservations can be cancelled.");

                var today = HotelTime.Today(_timeProvider);
                if (!staff && today >= res.CheckInDate)
                    return ServiceResult<string>.Fail("Reservations can only be cancelled before the check-in date. Please contact the front desk.");

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    await _stayRepo.UpdateStatusAsync(reservationId, ReservationStatuses.Cancelled, conn, tx);
                    await _lineRepo.BulkUpdatePendingStatusAsync(reservationId, ServiceRequestStatuses.Declined, conn, tx);
                    decimal paid = await _paymentRepo.SumPaidAsync(reservationId, conn, tx);
                    await tx.CommitAsync();

                    string msg = paid > 0
                        ? $"Reservation #{reservationId} cancelled. {FormatMoney(paid)} was paid — handle the refund at the front desk."
                        : $"Reservation #{reservationId} cancelled.";

                    return ServiceResult<string>.Ok(msg);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<string>.Fail("Unable to cancel the reservation right now.");
            }
        }

        public async Task<ServiceResult<bool>> CheckInAsync(long reservationId)
        {
            if (!IsStaff())
                return ServiceResult<bool>.Fail("Only staff members can check guests in.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (res.Status != ReservationStatuses.Confirmed)
                    return ServiceResult<bool>.Fail("Only confirmed reservations can be checked in.");

                var today = HotelTime.Today(_timeProvider);
                if (today < res.CheckInDate)
                    return ServiceResult<bool>.Fail($"Cannot check in before {FormatDate(res.CheckInDate)}.");

                if (today >= res.CheckOutDate)
                    return ServiceResult<bool>.Fail("This reservation's check-out date has already passed.");

                var room = await _roomRepo.GetByIdAsync(res.RoomId);
                if (room is null || room.Status == RoomStatuses.Maintenance)
                    return ServiceResult<bool>.Fail($"Room {res.RoomNumber} is currently under maintenance.");

                if (room.Status == RoomStatuses.Occupied)
                    return ServiceResult<bool>.Fail($"Room {res.RoomNumber} is currently occupied by another stay.");

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    await _stayRepo.UpdateStatusAsync(reservationId, ReservationStatuses.CheckedIn, conn, tx);
                    await _stayRepo.UpdateRoomStatusAsync(res.RoomId, RoomStatuses.Occupied, conn, tx);
                    await tx.CommitAsync();
                    return ServiceResult<bool>.Ok(true);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to check in right now.");
            }
        }

        public async Task<ServiceResult<bool>> CheckOutAsync(long reservationId)
        {
            if (!IsStaff())
                return ServiceResult<bool>.Fail("Only staff members can check guests out.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (res.Status != ReservationStatuses.CheckedIn)
                    return ServiceResult<bool>.Fail("Only checked-in reservations can be checked out.");

                if (res.Balance > 0)
                    return ServiceResult<bool>.Fail($"Record the remaining {FormatMoney(res.Balance)} before checking out.");

                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    await _stayRepo.UpdateStatusAsync(reservationId, ReservationStatuses.CheckedOut, conn, tx);
                    await _stayRepo.UpdateRoomStatusAsync(res.RoomId, RoomStatuses.Vacant, conn, tx);
                    await tx.CommitAsync();
                    return ServiceResult<bool>.Ok(true);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to check out right now.");
            }
        }

        private bool IsStaff() => _currentUser.User?.Role is UserRoles.Admin or UserRoles.FrontDesk;

        private static string FormatMoney(decimal amount) => "₱" + amount.ToString("N2", PhCulture);
        private static string FormatDate(DateOnly d) => d.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        private static string? ValidateDatesAndGuests(
            DateOnly checkIn,
            DateOnly checkOut,
            int numGuests,
            RoomListItem room,
            RoomType roomType,
            DateOnly today)
        {
            if (room.Status == RoomStatuses.Maintenance)
                return $"Room {room.RoomNumber} is currently under maintenance.";

            if (checkIn < today)
                return "Check-in date cannot be in the past.";

            if (checkIn > today.AddDays(365))
                return "Check-in date cannot be more than 365 days in the future.";

            if (checkOut <= checkIn)
                return "Check-out date must be after check-in date.";

            int nights = checkOut.DayNumber - checkIn.DayNumber;
            if (nights > 30)
                return "Stay length cannot exceed 30 nights.";

            if (numGuests < 1 || numGuests > roomType.MaxOccupancy)
                return $"Room {room.RoomNumber} ({roomType.Name}) allows up to {roomType.MaxOccupancy} guest(s).";

            return null;
        }

        private static string? ValidateAddOnQuantities(IReadOnlyList<(long ServiceId, int Quantity)>? addOns)
        {
            if (addOns is null) return null;
            foreach (var (_, qty) in addOns.Where(a => a.ServiceId > 0))
            {
                if (qty < 1 || qty > 20)
                    return "Service quantity must be between 1 and 20.";
            }
            return null;
        }
    }
}
