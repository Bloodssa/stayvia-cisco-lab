namespace db1.Entities.Enums
{
    public static class RoomStatuses
    {
        public const string Vacant = "Vacant";
        public const string Occupied = "Occupied";
        public const string Maintenance = "Maintenance";

        public static readonly string[] All = [Vacant, Occupied, Maintenance];
    }
}

