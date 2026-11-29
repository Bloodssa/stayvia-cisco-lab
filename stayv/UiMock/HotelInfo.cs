namespace stayv.UiMock;

public record HotelFacility(string IconName, string Label);

public static class HotelInfo
{
    public const string Name = "Stayvia";
    public const string Tagline = "A quiet 12-room boutique hotel in Lahug, Cebu City.";
    public const string Address = "48 Salinas Drive, Lahug, Cebu City 6000";
    public const string Phone = "+63 32 231 8490";
    public const string Email = "desk@stayvia.ph";
    public const string CheckInTime = "2:00 PM";
    public const string CheckOutTime = "12:00 NN";
    public const string FrontDeskHours = "Open 24 hours";
    public const string ConfirmationNote = "The front desk usually confirms within the day.";
    public const string CancellationNote = "Free cancellation before your check-in date. Contact the front desk for any changes.";

    public static string? ServiceUnitHint(string? serviceName)
    {
        var n = (serviceName ?? "").ToLowerInvariant();
        if (n.Contains("breakfast") || n.Contains("meal") || n.Contains("dinner")) return "per person";
        if (n.Contains("laundry")) return "per kg";
        if (n.Contains("transfer") || n.Contains("airport") || n.Contains("shuttle")) return "per trip";
        if (n.Contains("spa") || n.Contains("massage")) return "per session";
        if (n.Contains("bed") || n.Contains("pillow")) return "per night";
        return null;
    }
    public const int YearOpened = 2019;
    public const string MapUrl = "https://www.google.com/maps/search/?api=1&query=48+Salinas+Drive+Lahug+Cebu+City+6000";
    public const string About =
        "Twelve rooms across three floors, five minutes from IT Park. " +
        "Straightforward rates, daily housekeeping, and a front desk staffed around the clock.";

    public static readonly IReadOnlyList<HotelFacility> Facilities =
    [
        new("wifi", "Free Wi-Fi"),
        new("waves", "Lap pool"),
        new("dumbbell", "Fitness gym"),
        new("parking", "Free parking"),
        new("leaf", "Spa"),
        new("snowflake", "Air conditioning"),
        new("utensils", "Restaurant"),
        new("clock", "24h front desk")
    ];

    // TODO: no amenities table in DB
    public static IReadOnlyList<string> RoomAmenities(string roomTypeName)
    {
        var n = roomTypeName.ToLowerInvariant();
        if (n.Contains("suite"))
        {
            return ["Wi-Fi", "Air conditioning", "Hot shower", "Smart TV", "Balcony", "Living area"];
        }
        if (n.Contains("deluxe"))
        {
            return ["Wi-Fi", "Air conditioning", "Hot shower", "Smart TV", "Balcony"];
        }
        if (n.Contains("double"))
        {
            return ["Wi-Fi", "Air conditioning", "Hot shower", "Smart TV"];
        }
        return ["Wi-Fi", "Air conditioning", "Hot shower", "Work desk"];
    }

    public static string BedSummary(string roomTypeName)
    {
        var n = roomTypeName.ToLowerInvariant();
        if (n.Contains("suite")) return "1 King bed";
        if (n.Contains("deluxe")) return "1 Queen bed";
        if (n.Contains("double")) return "1 Double bed";
        return "1 Single bed";
    }
}
