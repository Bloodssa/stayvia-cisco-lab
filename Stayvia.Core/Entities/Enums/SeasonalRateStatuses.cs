namespace db1.Entities.Enums
{
    public static class SeasonalRateStatuses
    {
        public const string Scheduled = "Scheduled";
        public const string Disabled = "Disabled";
        public const string Cancelled = "Cancelled";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Scheduled,
            Disabled,
            Cancelled
        };
    }
}

