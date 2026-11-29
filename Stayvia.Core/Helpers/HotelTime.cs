namespace db1.Helpers
{
    public static class HotelTime
    {
        private static readonly TimeZoneInfo ManilaTz = ResolveManilaTimeZone();

        public static DateTime Now(TimeProvider timeProvider)
            => TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, ManilaTz);

        public static DateOnly Today(TimeProvider timeProvider)
            => DateOnly.FromDateTime(Now(timeProvider));

        private static TimeZoneInfo ResolveManilaTimeZone()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila");
            }
            catch
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time");
                }
                catch
                {
                    return TimeZoneInfo.Local;
                }
            }
        }
    }
}

