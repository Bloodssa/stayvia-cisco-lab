// UI prototype store. Replace with Core services + DB later.
using db1.Entities.Enums;

namespace stayv.UiMock;

public sealed class MockStore
{
    private readonly object _gate = new();

    private readonly List<RoomTypeRow> _roomTypes = [.. MockData.RoomTypes];
    private readonly List<SeasonalRateRow> _seasonalRates = [.. MockData.SeasonalRates];
    private readonly List<RoomRow> _rooms = [.. MockData.Rooms];
    private readonly List<RoomImageRow> _roomImages = [.. MockData.RoomImages];
    private readonly List<UserRow> _users = [.. MockData.Users];
    private readonly List<ServiceRow> _services = [.. MockData.Services];
    private readonly List<ReservationRow> _reservations = [.. MockData.Reservations];
    private readonly List<ReservationServiceRow> _reservationServices = [.. MockData.ReservationServices];
    private readonly List<PaymentRow> _payments = [.. MockData.Payments];

    public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public IReadOnlyList<RoomTypeRow> RoomTypes { get { lock (_gate) return [.. _roomTypes]; } }
    public IReadOnlyList<SeasonalRateRow> SeasonalRates { get { lock (_gate) return [.. _seasonalRates]; } }
    public IReadOnlyList<RoomRow> Rooms { get { lock (_gate) return [.. _rooms]; } }
    public IReadOnlyList<RoomImageRow> RoomImages { get { lock (_gate) return [.. _roomImages]; } }
    public IReadOnlyList<UserRow> Users { get { lock (_gate) return [.. _users]; } }
    public IReadOnlyList<ServiceRow> Services { get { lock (_gate) return [.. _services]; } }
    public IReadOnlyList<ReservationRow> Reservations { get { lock (_gate) return [.. _reservations]; } }
    public IReadOnlyList<ReservationServiceRow> ReservationServices { get { lock (_gate) return [.. _reservationServices]; } }
    public IReadOnlyList<PaymentRow> Payments { get { lock (_gate) return [.. _payments]; } }

    public UserRow? GetUser(long userId) { lock (_gate) return _users.FirstOrDefault(u => u.user_id == userId); }
    public RoomRow? GetRoom(long roomId) { lock (_gate) return _rooms.FirstOrDefault(r => r.room_id == roomId); }
    public RoomTypeRow? GetRoomType(long roomTypeId) { lock (_gate) return _roomTypes.FirstOrDefault(rt => rt.room_type_id == roomTypeId); }
    public ServiceRow? GetService(long serviceId) { lock (_gate) return _services.FirstOrDefault(s => s.service_id == serviceId); }
    public ReservationRow? GetReservation(long reservationId) { lock (_gate) return _reservations.FirstOrDefault(r => r.reservation_id == reservationId); }

    public int GetNights(ReservationRow r) => Math.Max(1, r.check_out_date.DayNumber - r.check_in_date.DayNumber);

    public decimal GetPaidAmount(long reservationId)
    {
        lock (_gate)
            return _payments.Where(p => p.reservation_id == reservationId).Sum(p => p.amount_paid);
    }

    public decimal GetBalance(ReservationRow r) => Math.Max(0m, r.total_amount - GetPaidAmount(r.reservation_id));

    public string GetSeasonalStatus(SeasonalRateRow s)
    {
        if (s.end_date < Today) return "Expired";
        if (s.start_date > Today) return "Upcoming";
        return "Active";
    }

    public bool IsRoomAvailable(long roomId, DateOnly checkIn, DateOnly checkOut, int guests = 1)
    {
        if (checkOut <= checkIn || checkIn < Today) return false;

        lock (_gate)
        {
            var room = _rooms.FirstOrDefault(r => r.room_id == roomId);
            if (room is null || room.status == "Maintenance") return false;

            var roomType = _roomTypes.FirstOrDefault(rt => rt.room_type_id == room.room_type_id);
            if (roomType is null || guests > roomType.max_occupancy) return false;

            var hasOverlap = _reservations.Any(r =>
                r.room_id == roomId &&
                r.status is "Pending" or "Confirmed" or "Checked-in" &&
                r.check_in_date < checkOut &&
                checkIn < r.check_out_date);

            return !hasOverlap;
        }
    }

    public ReservationRow? CreateReservationRequest(
        long userId,
        long roomId,
        DateOnly checkIn,
        DateOnly checkOut,
        int numGuests,
        string? notes,
        IReadOnlyList<(long ServiceId, int Quantity)>? requestedServices = null,
        string initialStatus = "Pending")
    {
        lock (_gate)
        {
            var room = _rooms.FirstOrDefault(r => r.room_id == roomId);
            if (room is null || room.status == "Maintenance") return null;

            var roomType = _roomTypes.FirstOrDefault(rt => rt.room_type_id == room.room_type_id);
            if (roomType is null || numGuests > roomType.max_occupancy || checkOut <= checkIn) return null;

            var hasOverlap = _reservations.Any(r =>
                r.room_id == roomId &&
                r.status is "Pending" or "Confirmed" or "Checked-in" &&
                r.check_in_date < checkOut &&
                checkIn < r.check_out_date);
            if (hasOverlap) return null;

            var svcItems = new List<(ServiceRow Service, int Quantity)>();
            if (requestedServices is not null)
            {
                foreach (var (svcId, qty) in requestedServices)
                {
                    if (qty <= 0) continue;
                    var svc = _services.FirstOrDefault(s => s.service_id == svcId);
                    if (svc is not null) svcItems.Add((svc, qty));
                }
            }

            var quote = Pricing.Quote(roomType, checkIn, checkOut, _seasonalRates, svcItems);
            var nextId = _reservations.Count == 0 ? 1001 : _reservations.Max(r => r.reservation_id) + 1;

            var created = new ReservationRow(
                nextId,
                userId,
                roomId,
                checkIn,
                checkOut,
                initialStatus,
                Today,
                quote.Total,
                numGuests,
                notes);

            _reservations.Add(created);

            foreach (var (svc, qty) in svcItems)
            {
                var nextSvcId = _reservationServices.Count == 0 ? 1 : _reservationServices.Max(x => x.reservation_service_id) + 1;
                _reservationServices.Add(new ReservationServiceRow(
                    nextSvcId,
                    nextId,
                    svc.service_id,
                    qty,
                    svc.price * qty,
                    "Pending",
                    Today,
                    notes));
            }

            return created;
        }
    }

    public bool CancelReservation(long reservationId, long? onlyIfUserId = null)
    {
        lock (_gate)
        {
            var idx = _reservations.FindIndex(r => r.reservation_id == reservationId);
            if (idx < 0) return false;
            var res = _reservations[idx];
            if (onlyIfUserId.HasValue && res.user_id != onlyIfUserId.Value) return false;
            if (res.status is not ("Pending" or "Confirmed")) return false;

            _reservations[idx] = res with { status = "Cancelled" };
            return true;
        }
    }

    public bool UpdateReservationStatus(long reservationId, string newStatus)
    {
        lock (_gate)
        {
            var idx = _reservations.FindIndex(r => r.reservation_id == reservationId);
            if (idx < 0) return false;
            var res = _reservations[idx];
            _reservations[idx] = res with { status = newStatus };

            var roomIdx = _rooms.FindIndex(rm => rm.room_id == res.room_id);
            if (roomIdx >= 0)
            {
                if (newStatus == "Checked-in")
                    _rooms[roomIdx] = _rooms[roomIdx] with { status = "Occupied" };
                else if (newStatus is "Checked-out" or "Cancelled")
                    _rooms[roomIdx] = _rooms[roomIdx] with { status = "Available" };
            }
            return true;
        }
    }

    public ReservationServiceRow? RequestService(long reservationId, long serviceId, int quantity, string? notes = null)
    {
        if (quantity <= 0) return null;
        lock (_gate)
        {
            var res = _reservations.FirstOrDefault(r => r.reservation_id == reservationId);
            var svc = _services.FirstOrDefault(s => s.service_id == serviceId);
            if (res is null || svc is null) return null;
            if (res.status is not ("Confirmed" or "Checked-in")) return null;

            var nextId = _reservationServices.Count == 0 ? 1 : _reservationServices.Max(x => x.reservation_service_id) + 1;
            var row = new ReservationServiceRow(
                nextId,
                reservationId,
                serviceId,
                quantity,
                svc.price * quantity,
                "Pending",
                Today,
                notes);

            _reservationServices.Add(row);
            return row;
        }
    }

    public bool UpdateServiceRequestStatus(long reservationServiceId, string newStatus)
    {
        lock (_gate)
        {
            var idx = _reservationServices.FindIndex(s => s.reservation_service_id == reservationServiceId);
            if (idx < 0) return false;
            var req = _reservationServices[idx];
            var wasApproved = req.status == "Approved";
            _reservationServices[idx] = req with { status = newStatus };

            if (!wasApproved && newStatus == "Approved")
            {
                var rIdx = _reservations.FindIndex(r => r.reservation_id == req.reservation_id);
                if (rIdx >= 0)
                    _reservations[rIdx] = _reservations[rIdx] with { total_amount = _reservations[rIdx].total_amount + req.subtotal };
            }
            else if (wasApproved && newStatus != "Approved")
            {
                var rIdx = _reservations.FindIndex(r => r.reservation_id == req.reservation_id);
                if (rIdx >= 0)
                    _reservations[rIdx] = _reservations[rIdx] with { total_amount = Math.Max(0m, _reservations[rIdx].total_amount - req.subtotal) };
            }
            return true;
        }
    }

    public PaymentRow RecordPayment(long reservationId, string paymentName, string paymentMethod, DateOnly paymentDate, decimal amountPaid)
    {
        lock (_gate)
        {
            var nextId = _payments.Count == 0 ? 1 : _payments.Max(p => p.payment_id) + 1;
            var row = new PaymentRow(nextId, reservationId, paymentName, paymentMethod, paymentDate, amountPaid);
            _payments.Add(row);
            return row;
        }
    }

    public RoomTypeRow SaveRoomType(long? id, string name, decimal weekdayRate, decimal weekendRate, int maxOccupancy)
    {
        lock (_gate)
        {
            if (id.HasValue)
            {
                var idx = _roomTypes.FindIndex(rt => rt.room_type_id == id.Value);
                if (idx >= 0)
                {
                    var updated = new RoomTypeRow(id.Value, name, weekdayRate, weekendRate, maxOccupancy);
                    _roomTypes[idx] = updated;
                    return updated;
                }
            }

            var nextId = _roomTypes.Count == 0 ? 1 : _roomTypes.Max(rt => rt.room_type_id) + 1;
            var created = new RoomTypeRow(nextId, name, weekdayRate, weekendRate, maxOccupancy);
            _roomTypes.Add(created);
            return created;
        }
    }

    public SeasonalRateRow SaveSeasonalRate(long? id, long roomTypeId, string name, DateOnly startDate, DateOnly endDate, decimal multiplier)
    {
        lock (_gate)
        {
            if (id.HasValue)
            {
                var idx = _seasonalRates.FindIndex(s => s.seasonal_rate_id == id.Value);
                if (idx >= 0)
                {
                    var updated = new SeasonalRateRow(id.Value, roomTypeId, name, startDate, endDate, multiplier);
                    _seasonalRates[idx] = updated;
                    return updated;
                }
            }

            var nextId = _seasonalRates.Count == 0 ? 1 : _seasonalRates.Max(s => s.seasonal_rate_id) + 1;
            var created = new SeasonalRateRow(nextId, roomTypeId, name, startDate, endDate, multiplier);
            _seasonalRates.Add(created);
            return created;
        }
    }

    public ServiceRow SaveService(long? id, string name, decimal price)
    {
        lock (_gate)
        {
            if (id.HasValue)
            {
                var idx = _services.FindIndex(s => s.service_id == id.Value);
                if (idx >= 0)
                {
                    var updated = new ServiceRow(id.Value, name, price);
                    _services[idx] = updated;
                    return updated;
                }
            }

            var nextId = _services.Count == 0 ? 1 : _services.Max(s => s.service_id) + 1;
            var created = new ServiceRow(nextId, name, price);
            _services.Add(created);
            return created;
        }
    }

    public RoomRow SaveRoom(long? id, long roomTypeId, string roomNumber, int floorNumber, string status)
    {
        lock (_gate)
        {
            if (id.HasValue)
            {
                var idx = _rooms.FindIndex(r => r.room_id == id.Value);
                if (idx >= 0)
                {
                    var updated = new RoomRow(id.Value, roomTypeId, roomNumber, floorNumber, status);
                    _rooms[idx] = updated;
                    return updated;
                }
            }

            var nextId = _rooms.Count == 0 ? 1 : _rooms.Max(r => r.room_id) + 1;
            var created = new RoomRow(nextId, roomTypeId, roomNumber, floorNumber, status);
            _rooms.Add(created);
            return created;
        }
    }

    public UserRow SaveUser(long? id, string fullName, string username, string email, string role, string contactNumber, string address)
    {
        lock (_gate)
        {
            if (id.HasValue)
            {
                var idx = _users.FindIndex(u => u.user_id == id.Value);
                if (idx >= 0)
                {
                    var updated = new UserRow(id.Value, fullName, username, email, role, contactNumber, address);
                    _users[idx] = updated;
                    return updated;
                }
            }

            var nextId = _users.Count == 0 ? 1 : _users.Max(u => u.user_id) + 1;
            var created = new UserRow(nextId, fullName, username, email, role, contactNumber, address);
            _users.Add(created);
            return created;
        }
    }

    public UserRow? UpdateUserProfile(long userId, string fullName, string email, string contactNumber, string address)
    {
        lock (_gate)
        {
            var idx = _users.FindIndex(u => u.user_id == userId);
            if (idx < 0) return null;
            var existing = _users[idx];
            var updated = existing with
            {
                full_name = fullName,
                email = email,
                contact_number = contactNumber,
                address = address
            };
            _users[idx] = updated;
            return updated;
        }
    }

    public UserRow EnsureGuestUser(long userId, string fullName, string username, string email)
    {
        lock (_gate)
        {
            var existing = _users.FirstOrDefault(u => u.user_id == userId);
            if (existing is not null) return existing;
            var created = new UserRow(userId, fullName, username, email, UserRoles.Guest, "", "");
            _users.Add(created);
            return created;
        }
    }
}

