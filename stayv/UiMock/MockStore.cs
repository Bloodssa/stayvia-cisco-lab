// UI prototype store. Replace with Core services + DB later.
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;

namespace stayv.UiMock;

public sealed class MockStore
{
    private readonly object _gate = new();

    private readonly List<UserRow> _users = [.. MockData.Users];
    private readonly List<ReservationRow> _reservations = [.. MockData.Reservations];
    private readonly List<ReservationServiceRow> _reservationServices = [.. MockData.ReservationServices];
    private readonly List<PaymentRow> _payments = [.. MockData.Payments];

    public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public IReadOnlyList<UserRow> Users { get { lock (_gate) return [.. _users]; } }
    public IReadOnlyList<ReservationRow> Reservations { get { lock (_gate) return [.. _reservations]; } }
    public IReadOnlyList<ReservationServiceRow> ReservationServices { get { lock (_gate) return [.. _reservationServices]; } }
    public IReadOnlyList<PaymentRow> Payments { get { lock (_gate) return [.. _payments]; } }

    public UserRow? GetUser(long userId) { lock (_gate) return _users.FirstOrDefault(u => u.user_id == userId); }
    public ReservationRow? GetReservation(long reservationId) { lock (_gate) return _reservations.FirstOrDefault(r => r.reservation_id == reservationId); }

    public int GetNights(ReservationRow r) => Math.Max(1, r.check_out_date.DayNumber - r.check_in_date.DayNumber);

    public decimal GetPaidAmount(long reservationId)
    {
        lock (_gate)
            return _payments.Where(p => p.reservation_id == reservationId).Sum(p => p.amount_paid);
    }

    public decimal GetBalance(ReservationRow r) => Math.Max(0m, r.total_amount - GetPaidAmount(r.reservation_id));

    public bool IsRoomAvailable(RoomListItem? room, DateOnly checkIn, DateOnly checkOut, int guests = 1)
    {
        if (checkOut <= checkIn || checkIn < Today) return false;
        if (room is null || room.Status == RoomStatuses.Maintenance) return false;
        if (guests > room.MaxOccupancy) return false;

        lock (_gate)
        {
            var hasOverlap = _reservations.Any(r =>
                r.room_id == room.RoomId &&
                r.status is "Pending" or "Confirmed" or "Checked-in" &&
                r.check_in_date < checkOut &&
                checkIn < r.check_out_date);

            return !hasOverlap;
        }
    }

    public ReservationRow? CreateReservationRequest(
        long userId,
        RoomListItem room,
        RoomType roomType,
        DateOnly checkIn,
        DateOnly checkOut,
        int numGuests,
        string? notes,
        decimal totalAmount,
        IReadOnlyList<(long ServiceId, decimal Price, int Quantity)>? requestedServices = null,
        string initialStatus = "Pending")
    {
        lock (_gate)
        {
            if (room.Status == RoomStatuses.Maintenance) return null;
            if (numGuests > roomType.MaxOccupancy || checkOut <= checkIn) return null;

            var hasOverlap = _reservations.Any(r =>
                r.room_id == room.RoomId &&
                r.status is "Pending" or "Confirmed" or "Checked-in" &&
                r.check_in_date < checkOut &&
                checkIn < r.check_out_date);
            if (hasOverlap) return null;

            var nextId = _reservations.Count == 0 ? 1001 : _reservations.Max(r => r.reservation_id) + 1;

            var created = new ReservationRow(
                nextId,
                userId,
                room.RoomId,
                checkIn,
                checkOut,
                initialStatus,
                Today,
                totalAmount,
                numGuests,
                notes);

            _reservations.Add(created);

            if (requestedServices is not null)
            {
                foreach (var (svcId, price, qty) in requestedServices)
                {
                    if (qty <= 0) continue;
                    var nextSvcId = _reservationServices.Count == 0 ? 1 : _reservationServices.Max(x => x.reservation_service_id) + 1;
                    _reservationServices.Add(new ReservationServiceRow(
                        nextSvcId,
                        nextId,
                        svcId,
                        qty,
                        price * qty,
                        "Pending",
                        Today,
                        notes));
                }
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
            return true;
        }
    }

    public ReservationServiceRow? RequestService(long reservationId, long serviceId, decimal unitPrice, int quantity, string? notes = null)
    {
        if (quantity <= 0) return null;
        lock (_gate)
        {
            var res = _reservations.FirstOrDefault(r => r.reservation_id == reservationId);
            if (res is null) return null;
            if (res.status is not ("Confirmed" or "Checked-in")) return null;

            var nextId = _reservationServices.Count == 0 ? 1 : _reservationServices.Max(x => x.reservation_service_id) + 1;
            var row = new ReservationServiceRow(
                nextId,
                reservationId,
                serviceId,
                quantity,
                unitPrice * quantity,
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

