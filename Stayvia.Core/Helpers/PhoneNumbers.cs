using System.Text;

namespace Stayvia.Core.Helpers
{
    public static class PhoneNumbers
    {
        public static readonly (string Code, string Label)[] CountryCodes =
        [
            ("+63", "Philippines (+63)"),
            ("+1", "US/Canada (+1)"),
            ("+44", "UK (+44)"),
            ("+61", "Australia (+61)"),
            ("+65", "Singapore (+65)"),
            ("+81", "Japan (+81)"),
            ("+82", "South Korea (+82)"),
            ("+86", "China (+86)"),
            ("+971", "UAE (+971)")
        ];

        // Longest codes first so +971 matches before +9, etc.
        private static readonly string[] KnownCodes =
            CountryCodes.Select(c => c.Code).OrderByDescending(c => c.Length).ToArray();

        public static string Normalize(string? countryCode, string? national)
        {
            var ccDigits = DigitsOnly(countryCode);
            if (string.IsNullOrEmpty(ccDigits))
                ccDigits = "63";

            var raw = (national ?? string.Empty).Trim();

            // If the user pasted an E.164 number directly into the national box, keep it if it starts with '+'
            if (raw.StartsWith('+'))
            {
                var all = DigitsOnly(raw);
                return all.Length > 0 ? "+" + all : string.Empty;
            }

            var natDigits = DigitsOnly(raw);
            if (natDigits.StartsWith('0'))
                natDigits = natDigits.TrimStart('0');

            if (string.IsNullOrEmpty(natDigits))
                return string.Empty;

            return "+" + ccDigits + natDigits;
        }

        public static bool IsValid(string? e164)
        {
            if (string.IsNullOrWhiteSpace(e164) || !e164.StartsWith('+'))
                return false;

            var digits = e164[1..];
            if (digits.Length is < 8 or > 15)
                return false;

            foreach (char c in digits)
            {
                if (c < '0' || c > '9')
                    return false;
            }

            if (e164.StartsWith("+63", StringComparison.Ordinal))
            {
                var national = digits[2..];
                if (national.Length == 10 && national[0] == '9')
                    return true;

                // Landlines: 9–10 digits starting with 2–8
                if (national.Length is 9 or 10 && national[0] is >= '2' and <= '8')
                    return true;

                return false;
            }

            return true;
        }

        public static string Format(string? e164)
        {
            if (string.IsNullOrWhiteSpace(e164))
                return string.Empty;

            if (!IsValid(e164))
                return e164;

            // PH mobile: +63 917 123 4567
            if (e164.StartsWith("+63", StringComparison.Ordinal))
            {
                var nat = e164[3..];
                if (nat.Length == 10 && nat[0] == '9')
                    return $"+63 {nat[..3]} {nat[3..6]} {nat[6..]}";

                // Metro Manila landline: +63 2 8123 4567
                if (nat.Length == 9 && nat[0] == '2')
                    return $"+63 2 {nat[1..5]} {nat[5..]}";

                // Other PH landlines: +63 XX XXX XXXX
                if (nat.Length >= 9)
                    return $"+63 {nat[..2]} {nat[2..5]} {nat[5..]}";
            }

            foreach (var code in KnownCodes)
            {
                if (e164.StartsWith(code, StringComparison.Ordinal))
                {
                    var rest = e164[code.Length..];
                    return $"{code} {GroupDigits(rest)}";
                }
            }

            return $"+{GroupDigits(e164[1..])}";
        }

        public static bool TrySplit(string? e164, out string countryCode, out string national)
        {
            if (!string.IsNullOrWhiteSpace(e164) && IsValid(e164))
            {
                foreach (var code in KnownCodes)
                {
                    if (e164.StartsWith(code, StringComparison.Ordinal))
                    {
                        countryCode = code;
                        national = e164[code.Length..];
                        return true;
                    }
                }
            }

            countryCode = "+63";
            national = e164?.Trim() ?? string.Empty;
            return false;
        }

        private static string DigitsOnly(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (c is >= '0' and <= '9')
                    sb.Append(c);
            }
            return sb.ToString();
        }

        private static string GroupDigits(string digits)
        {
            if (digits.Length <= 4)
                return digits;

            var sb = new StringBuilder();
            int i = 0;
            while (i < digits.Length)
            {
                int remaining = digits.Length - i;
                int take = remaining <= 4 ? remaining : 3;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(digits.AsSpan(i, take));
                i += take;
            }
            return sb.ToString();
        }
    }
}

