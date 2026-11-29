using db1.Entities.Enums;

namespace db1.Helpers
{
    public static class SeasonStatus
    {
        public const string Active = "Active";
        public const string Upcoming = "Upcoming";
        public const string Ended = "Ended";
        public const string Disabled = SeasonalRateStatuses.Disabled;
        public const string Cancelled = SeasonalRateStatuses.Cancelled;

        public static string Compute(DateOnly startDate, DateOnly endDate, DateOnly today)
        {
            if (endDate < today) return Ended;
            if (startDate > today) return Upcoming;
            return Active;
        }

        public static string Compute(string dbStatus, DateOnly startDate, DateOnly endDate, DateOnly today)
        {
            if (string.Equals(dbStatus, SeasonalRateStatuses.Disabled, StringComparison.OrdinalIgnoreCase))
                return Disabled;
            if (string.Equals(dbStatus, SeasonalRateStatuses.Cancelled, StringComparison.OrdinalIgnoreCase))
                return Cancelled;
            return Compute(startDate, endDate, today);
        }
    }
}

