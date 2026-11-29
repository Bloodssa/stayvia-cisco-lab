namespace db1.Entities.Enums
{
    public static class PaymentMethods
    {
        public const string Cash = "Cash";
        public const string Card = "Card";
        public const string EWallet = "EWallet";
        public const string BankTransfer = "BankTransfer";

        public static readonly string[] All = { Cash, Card, EWallet, BankTransfer };

        public static string GetDisplayLabel(string? method) => method?.Trim() switch
        {
            Cash => "Cash",
            Card => "Card",
            EWallet or "E-Wallet" => "E-Wallet",
            BankTransfer or "Bank Transfer" => "Bank Transfer",
            _ => method ?? string.Empty
        };

        public static string FromDisplayLabel(string? label) => label?.Trim() switch
        {
            "Cash" => Cash,
            "Card" => Card,
            "E-Wallet" or "EWallet" => EWallet,
            "Bank Transfer" or "BankTransfer" => BankTransfer,
            _ => label ?? string.Empty
        };

        public static readonly (string Value, string Label)[] Options =
        {
            (Cash, "Cash"),
            (Card, "Card"),
            (EWallet, "E-Wallet"),
            (BankTransfer, "Bank Transfer")
        };
    }
}

