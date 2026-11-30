namespace db1.Entities
{
    /// <summary>
    /// Normalized address belonging to a user (1:0..1 relationship).
    /// </summary>
    public class Address
    {
        public long AddressId { get; set; }
        public long UserId { get; set; }
        public string? HouseNumber { get; set; }
        public string Street { get; set; } = string.Empty;
        public string? Barangay { get; set; }
        public string City { get; set; } = string.Empty;
        public string? Province { get; set; }
        public string? PostalCode { get; set; }
        public string Country { get; set; } = "Philippines";
    }
}

