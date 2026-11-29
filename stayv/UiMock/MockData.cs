// UI-only mock data. Replace with Core services later.
using db1.Entities.Enums;

namespace stayv.UiMock;

public record RoomTypeRow(
    long room_type_id,
    string name,
    decimal base_week_day_rate,
    decimal base_week_end_rate,
    int max_occupancy);

public record SeasonalRateRow(
    long seasonal_rate_id,
    long room_type_id,
    string name,
    DateOnly start_date,
    DateOnly end_date,
    decimal rate_multiplier);

public record RoomRow(
    long room_id,
    long room_type_id,
    string room_number,
    int floor_number,
    string status);

public record RoomImageRow(
    long room_image_id,
    long room_id,
    string image_path,
    bool is_primary);

public record UserRow(
    long user_id,
    string full_name,
    string username,
    string email,
    string role,
    string contact_number,
    string address);

public record ServiceRow(
    long service_id,
    string name,
    decimal price);

public record ReservationRow(
    long reservation_id,
    long user_id,
    long room_id,
    DateOnly check_in_date,
    DateOnly check_out_date,
    string status,
    DateOnly date_booked,
    decimal total_amount,
    // TODO: needs num_guests / notes columns in DB
    int NumGuests = 1,
    string? Notes = null);

public record ReservationServiceRow(
    long reservation_service_id,
    long reservation_id,
    long service_id,
    int quantity,
    decimal subtotal,
    // TODO: needs status column in DB
    string status,
    DateOnly requested_date,
    string? notes = null);

public record PaymentRow(
    long payment_id,
    long reservation_id,
    string payment_name,
    string payment_method,
    DateOnly payment_date,
    decimal amount_paid);

public static class MockData
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public static readonly IReadOnlyList<RoomTypeRow> RoomTypes =
    [
        new(1, "Standard Single", 1800m, 2200m, 1),
        new(2, "Double Classic", 2600m, 3100m, 2),
        new(3, "Deluxe Queen", 3500m, 4200m, 3),
        new(4, "Executive Suite", 5800m, 6900m, 4)
    ];

    public static readonly IReadOnlyList<SeasonalRateRow> SeasonalRates =
    [
        new(1, 3, "Holiday Peak Season", Today.AddDays(-5), Today.AddDays(35), 1.25m),
        new(2, 4, "Summer Getaway", Today.AddDays(45), Today.AddDays(90), 1.20m)
    ];

    public static readonly IReadOnlyList<RoomRow> Rooms =
    [
        new(1, 1, "101", 1, "Available"),
        new(2, 1, "102", 1, "Occupied"),
        new(3, 2, "103", 1, "Available"),
        new(4, 2, "104", 1, "Maintenance"),
        new(5, 2, "201", 2, "Occupied"),
        new(6, 2, "202", 2, "Available"),
        new(7, 3, "203", 2, "Occupied"),
        new(8, 3, "204", 2, "Available"),
        new(9, 3, "301", 3, "Occupied"),
        new(10, 3, "302", 3, "Available"),
        new(11, 4, "303", 3, "Occupied"),
        new(12, 4, "304", 3, "Maintenance")
    ];

    public static readonly IReadOnlyList<RoomImageRow> RoomImages =
    [
        new(1, 1, "room-101-main.jpg", true),
        new(2, 1, "room-101-bath.jpg", false),
        new(3, 8, "room-204-main.jpg", true),
        new(4, 8, "room-204-view.jpg", false),
        new(5, 11, "room-303-suite.jpg", true)
    ];

    public static readonly IReadOnlyList<UserRow> Users =
    [
        new(1, "Mateo Reyes", "mreyes", "mateo.reyes@stayvia.ph", UserRoles.Admin, "0917-555-0101", "Makati City, Metro Manila"),
        new(2, "Clarissa Mendoza", "cmendoza", "clarissa.mendoza@stayvia.ph", UserRoles.FrontDesk, "0917-555-0102", "Pasig City, Metro Manila"),
        new(3, "Paolo Villanueva", "pvillanueva", "paolo.villanueva@stayvia.ph", UserRoles.FrontDesk, "0917-555-0103", "Quezon City, Metro Manila"),
        new(4, "Camille Santos", "csantos", "camille.santos@gmail.com", UserRoles.Guest, "0918-412-8831", "14 Mabini St, San Juan, Metro Manila"),
        new(5, "Rafael Cruz", "rcruz", "rafael.cruz@yahoo.com", UserRoles.Guest, "0919-203-4410", "88 Session Rd, Baguio City"),
        new(6, "Beatriz Aquino", "baquino", "beatriz.aquino@gmail.com", UserRoles.Guest, "0920-874-1129", "22 Ayala Ave, Makati City"),
        new(7, "Lorenzo Bautista", "lbautista", "lorenzo.bautista@gmail.com", UserRoles.Guest, "0917-631-9045", "5 Mango Ave, Cebu City"),
        new(8, "Isabel Navarro", "inavarro", "isabel.navarro@outlook.com", UserRoles.Guest, "0927-332-7741", "41 Rizal Blvd, Dumaguete City"),
        new(9, "Gabriel Torres", "gtorres", "gabriel.torres@gmail.com", UserRoles.Guest, "0915-990-1284", "19 Bonifacio St, Davao City"),
        new(10, "Sofia Mercado", "smercado", "sofia.mercado@gmail.com", UserRoles.Guest, "0916-745-3302", "7 Burgos St, Iloilo City")
    ];

    public static readonly IReadOnlyList<ServiceRow> Services =
    [
        new(1, "Breakfast Buffet", 450m),
        new(2, "Laundry Express", 350m),
        new(3, "Airport Transfer", 1200m),
        new(4, "Signature Spa Massage", 1600m)
    ];

    public static readonly IReadOnlyList<ReservationRow> Reservations =
    [
        new(1001, 4, 2, Today.AddDays(-2), Today, "Checked-in", Today.AddDays(-10), 5450m),
        new(1002, 5, 5, Today.AddDays(-3), Today, "Checked-in", Today.AddDays(-14), 9350m),
        new(1003, 6, 7, Today, Today.AddDays(3), "Confirmed", Today.AddDays(-7), 13250m),
        new(1004, 7, 8, Today, Today.AddDays(2), "Confirmed", Today.AddDays(-5), 8600m),
        new(1005, 8, 3, Today, Today.AddDays(1), "Pending", Today.AddDays(-2), 2600m),
        new(1006, 9, 9, Today.AddDays(-1), Today.AddDays(2), "Checked-in", Today.AddDays(-9), 13750m),
        new(1007, 10, 11, Today.AddDays(-2), Today.AddDays(3), "Checked-in", Today.AddDays(-12), 32400m),
        new(1008, 4, 6, Today.AddDays(2), Today.AddDays(5), "Confirmed", Today.AddDays(-4), 8300m),
        new(1009, 5, 10, Today.AddDays(4), Today.AddDays(6), "Pending", Today.AddDays(-1), 7700m),
        new(1010, 6, 1, Today.AddDays(-6), Today.AddDays(-3), "Checked-out", Today.AddDays(-20), 6250m),
        new(1011, 7, 3, Today.AddDays(-9), Today.AddDays(-6), "Checked-out", Today.AddDays(-22), 8300m),
        new(1012, 8, 6, Today.AddDays(-4), Today.AddDays(-2), "Cancelled", Today.AddDays(-15), 5200m)
    ];

    public static readonly IReadOnlyList<ReservationServiceRow> ReservationServices =
    [
        new(1, 1001, 1, 2, 900m, "Approved", Today.AddDays(-1)),
        new(2, 1002, 2, 1, 350m, "Approved", Today.AddDays(-2)),
        new(3, 1002, 1, 2, 900m, "Pending", Today),
        new(4, 1006, 3, 1, 1200m, "Approved", Today.AddDays(-1)),
        new(5, 1006, 4, 1, 1600m, "Pending", Today),
        new(6, 1007, 1, 4, 1800m, "Approved", Today.AddDays(-1)),
        new(7, 1007, 4, 1, 1600m, "Pending", Today),
        new(8, 1010, 2, 1, 350m, "Declined", Today.AddDays(-4))
    ];

    public static readonly IReadOnlyList<PaymentRow> Payments =
    [
        new(1, 1001, "Deposit", "GCash", Today.AddDays(-10), 2500m),
        new(2, 1001, "Partial", "Card", Today.AddDays(-2), 1500m),
        new(3, 1002, "Deposit", "Bank transfer", Today.AddDays(-14), 5000m),
        new(4, 1003, "Deposit", "Card", Today.AddDays(-7), 4500m),
        new(5, 1004, "Deposit", "GCash", Today.AddDays(-5), 3000m),
        new(6, 1006, "Deposit", "Cash", Today.AddDays(-1), 6000m),
        new(7, 1007, "Deposit", "Bank transfer", Today.AddDays(-12), 15000m),
        new(8, 1007, "Partial", "Card", Today.AddDays(-2), 10000m),
        new(9, 1010, "Deposit", "GCash", Today.AddDays(-20), 2000m),
        new(10, 1010, "Final", "Cash", Today.AddDays(-3), 4250m),
        new(11, 1011, "Final", "Card", Today.AddDays(-6), 8300m)
    ];

    public static UserRow? GetUser(long userId) => Users.FirstOrDefault(u => u.user_id == userId);
    public static RoomRow? GetRoom(long roomId) => Rooms.FirstOrDefault(r => r.room_id == roomId);
    public static RoomTypeRow? GetRoomType(long roomTypeId) => RoomTypes.FirstOrDefault(rt => rt.room_type_id == roomTypeId);
    public static ServiceRow? GetService(long serviceId) => Services.FirstOrDefault(s => s.service_id == serviceId);
    public static ReservationRow? GetReservation(long reservationId) => Reservations.FirstOrDefault(r => r.reservation_id == reservationId);

    public static int GetNights(ReservationRow r)
        => Math.Max(1, r.check_out_date.DayNumber - r.check_in_date.DayNumber);

    public static decimal GetPaidAmount(long reservationId)
        => Payments.Where(p => p.reservation_id == reservationId).Sum(p => p.amount_paid);

    public static decimal GetBalance(ReservationRow r)
        => Math.Max(0m, r.total_amount - GetPaidAmount(r.reservation_id));

    public static decimal GetServicesTotal(long reservationId)
        => ReservationServices
            .Where(rs => rs.reservation_id == reservationId && rs.status != "Declined")
            .Sum(rs => rs.subtotal);

    public static string GetSeasonalStatus(SeasonalRateRow s)
    {
        if (s.end_date < Today) return "Expired";
        if (s.start_date > Today) return "Upcoming";
        return "Active";
    }
}

