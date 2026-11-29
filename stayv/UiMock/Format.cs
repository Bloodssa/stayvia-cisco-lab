using System.Globalization;

namespace stayv.UiMock;

public static class Format
{
    private static readonly CultureInfo PhCulture = CultureInfo.GetCultureInfo("en-PH");

    public static string Money(decimal amount)
        => "₱" + amount.ToString("N2", PhCulture);

    public static string Date(DateOnly date)
        => date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string Date(DateTime date)
        => date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string DateWithDay(DateOnly date)
        => date.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string DateIso(DateOnly date)
        => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Initials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "G";
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    public static string Greeting(DateTime localNow) => localNow.Hour switch
    {
        < 12 => "Good morning",
        < 18 => "Good afternoon",
        _ => "Good evening"
    };

    public static string DaysUntilLabel(int days) => days switch
    {
        0 => "today",
        1 => "tomorrow",
        _ => $"in {days} days"
    };

    public static string NightsLeftLabel(int nights) => nights switch
    {
        0 => "check-out today",
        1 => "1 night left",
        _ => $"{nights} nights left"
    };
}

