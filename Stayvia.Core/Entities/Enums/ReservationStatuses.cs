namespace db1.Entities.Enums
{
    public static class ReservationStatuses
    {
        public const string Pending = "Pending";
        public const string Confirmed = "Confirmed";
        public const string CheckedIn = "CheckedIn";
        public const string CheckedOut = "CheckedOut";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All = [Pending, Confirmed, CheckedIn, CheckedOut, Cancelled];
    }
}

