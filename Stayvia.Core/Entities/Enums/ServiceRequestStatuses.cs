namespace db1.Entities.Enums
{
    public static class ServiceRequestStatuses
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Declined = "Declined";

        public static readonly string[] All = [Pending, Approved, Declined];
    }
}

