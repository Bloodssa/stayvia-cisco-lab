using db1.Entities.Enums;

namespace stayv.UiMock;

public static class StatusLabels
{
    public static string Room(string? status) => status?.Trim() switch
    {
        RoomStatuses.Vacant => "Available",
        RoomStatuses.Occupied => "Occupied",
        RoomStatuses.Maintenance => "Maintenance",
        _ => string.IsNullOrWhiteSpace(status) ? "Unknown" : status.Trim()
    };

    public static string Reservation(string? status) => status?.Trim() switch
    {
        ReservationStatuses.Pending => "Pending",
        ReservationStatuses.Confirmed => "Confirmed",
        ReservationStatuses.CheckedIn => "Checked in",
        ReservationStatuses.CheckedOut => "Checked out",
        ReservationStatuses.Cancelled => "Cancelled",
        _ => string.IsNullOrWhiteSpace(status) ? "Unknown" : status.Trim()
    };

    public static string GuestReservation(string? status) => status?.Trim() switch
    {
        ReservationStatuses.Pending => "Waiting for confirmation",
        ReservationStatuses.Confirmed => "Confirmed",
        ReservationStatuses.CheckedIn => "Checked in",
        ReservationStatuses.CheckedOut => "Completed",
        ReservationStatuses.Cancelled => "Cancelled",
        _ => string.IsNullOrWhiteSpace(status) ? "Unknown" : status.Trim()
    };

    public static string GuestServiceRequest(string? status) => status?.Trim() switch
    {
        ServiceRequestStatuses.Pending => "Requested",
        ServiceRequestStatuses.Approved => "Approved",
        ServiceRequestStatuses.Declined => "Declined",
        _ => string.IsNullOrWhiteSpace(status) ? "Unknown" : status.Trim()
    };

    public static string PaymentMethod(string? method) => method?.Trim() switch
    {
        PaymentMethods.Cash => "Cash",
        PaymentMethods.Card => "Card",
        PaymentMethods.EWallet => "E-wallet (GCash/Maya)",
        PaymentMethods.BankTransfer => "Bank transfer",
        _ => string.IsNullOrWhiteSpace(method) ? "Unknown" : method.Trim()
    };
}
