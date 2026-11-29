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

    public static string DateIso(DateOnly date)
        => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

