using System.Globalization;

namespace Stayvia.Core.Helpers
{
    public static class CurrencyFormatter
    {
        public static string Format(decimal amount)
            => "₱" + amount.ToString("N2", CultureInfo.InvariantCulture);
    }
}