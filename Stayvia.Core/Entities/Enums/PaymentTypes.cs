namespace db1.Entities.Enums
{
    public static class PaymentTypes
    {
        public const string Deposit = "Deposit";
        public const string Partial = "Partial";
        public const string Final = "Final";

        public static readonly string[] All = [Deposit, Partial, Final];
    }
}

