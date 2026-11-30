using System.Text.RegularExpressions;

namespace Stayvia.Core.Helpers
{
    public static class AddressHelper
    {
        private static readonly Regex NewlinesRegex = new(@"\s*[\r\n]+\s*", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new(@"[ \t]{2,}", RegexOptions.Compiled);
        private static readonly Regex MultiCommaRegex = new(@"(,\s*){2,}", RegexOptions.Compiled);

        public static string Normalize(string? address)
        {
            if (string.IsNullOrWhiteSpace(address))
                return string.Empty;

            var singleLine = NewlinesRegex.Replace(address.Trim(), ", ");
            singleLine = MultiSpaceRegex.Replace(singleLine, " ");
            singleLine = MultiCommaRegex.Replace(singleLine, ", ");
            return singleLine.Trim().Trim(',').Trim();
        }

        public static bool IsValid(string normalized)
            => normalized.Length is >= 5 and <= 255;
    }
}

