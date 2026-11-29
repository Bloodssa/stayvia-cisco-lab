namespace db1.Entities
{
    /// <summary>
    /// Represents an additional service that can be added to a reservation (e.g., room service, laundry)
    /// </summary>
    public class Service
    {
        public long ServiceId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }
}
