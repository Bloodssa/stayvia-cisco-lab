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
}

