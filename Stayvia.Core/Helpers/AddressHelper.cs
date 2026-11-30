using System.Text.RegularExpressions;
using db1.Entities;
using db1.Entities.Dto;

namespace Stayvia.Core.Helpers
{
    public static class AddressHelper
    {
        private static readonly Regex MultiSpaceRegex = new(@"[ \t]{2,}", RegexOptions.Compiled);

        private static string? Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            return MultiSpaceRegex.Replace(value.Trim(), " ");
        }

        public static Address Normalize(AddressInput? input, long userId = 0)
        {
            if (input is null)
                return new Address { UserId = userId, Country = "Philippines" };

            return new Address
            {
                UserId = userId,
                HouseNumber = Clean(input.HouseNumber),
                Street = Clean(input.Street) ?? string.Empty,
                Barangay = Clean(input.Barangay),
                City = Clean(input.City) ?? string.Empty,
                Province = Clean(input.Province),
                PostalCode = Clean(input.PostalCode),
                Country = Clean(input.Country) ?? "Philippines"
            };
        }

        public static AddressInput ToInput(Address? address)
        {
            if (address is null)
                return new AddressInput();

            return new AddressInput
            {
                HouseNumber = address.HouseNumber,
                Street = address.Street,
                Barangay = address.Barangay,
                City = address.City,
                Province = address.Province,
                PostalCode = address.PostalCode,
                Country = string.IsNullOrWhiteSpace(address.Country) ? "Philippines" : address.Country
            };
        }

        public static bool IsEmpty(Address? address)
        {
            if (address is null) return true;
            return string.IsNullOrWhiteSpace(address.HouseNumber)
                && string.IsNullOrWhiteSpace(address.Street)
                && string.IsNullOrWhiteSpace(address.Barangay)
                && string.IsNullOrWhiteSpace(address.City)
                && string.IsNullOrWhiteSpace(address.Province)
                && string.IsNullOrWhiteSpace(address.PostalCode);
        }

        public static bool IsEmpty(AddressInput? input)
        {
            if (input is null) return true;
            return string.IsNullOrWhiteSpace(input.HouseNumber)
                && string.IsNullOrWhiteSpace(input.Street)
                && string.IsNullOrWhiteSpace(input.Barangay)
                && string.IsNullOrWhiteSpace(input.City)
                && string.IsNullOrWhiteSpace(input.Province)
                && string.IsNullOrWhiteSpace(input.PostalCode);
        }

        public static bool IsValid(Address? address)
            => address is not null
               && !string.IsNullOrWhiteSpace(address.Street)
               && !string.IsNullOrWhiteSpace(address.City)
               && !string.IsNullOrWhiteSpace(address.Country);

        public static string Format(Address? address)
        {
            if (IsEmpty(address)) return string.Empty;

            var line1 = string.Join(" ", new[] { address!.HouseNumber, address.Street }
                .Where(s => !string.IsNullOrWhiteSpace(s)));

            var parts = new[]
            {
                line1,
                address.Barangay,
                address.City,
                address.Province,
                address.PostalCode,
                address.Country
            }.Where(s => !string.IsNullOrWhiteSpace(s));

            return string.Join(", ", parts);
        }

        public static (string FirstName, string LastName) SplitFullName(string? fullName)
        {
            var trimmed = Clean(fullName);
            if (string.IsNullOrEmpty(trimmed))
                return (string.Empty, string.Empty);

            var idx = trimmed.IndexOf(' ');
            if (idx < 0)
                return (trimmed, string.Empty);

            return (trimmed[..idx].Trim(), trimmed[(idx + 1)..].Trim());
        }
    }
}
