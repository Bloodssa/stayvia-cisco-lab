namespace db1.Helpers
{
    public static class SeasonStatus
    {
        public const string Active = "Active";
        public const string Upcoming = "Upcoming";
        public const string Expired = "Expired";

        public static string Compute(DateOnly startDate, DateOnly endDate, DateOnly today)
        {
            if (endDate < today) return Expired;
            if (startDate > today) return Upcoming;
            return Active;
        }
    }
}

