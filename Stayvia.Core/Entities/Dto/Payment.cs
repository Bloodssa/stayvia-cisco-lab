namespace db1.Entities.Dto
{
    public record PaymentListItem(
        long PaymentId,
        long ReservationId,
        string PaymentName,
        string PaymentMethod,
        DateTime PaymentDate,
        decimal AmountPaid);

    public record AddPaymentRequest(
        long ReservationId,
        string PaymentName,
        string PaymentMethod,
        decimal Amount);

    public record PaymentAdminListItem(
        long PaymentId,
        long ReservationId,
        string GuestName,
        string PaymentName,
        string PaymentMethod,
        DateTime PaymentDate,
        decimal AmountPaid);

    public record PaymentSummaryAggregate(
        decimal TotalAmount,
        int TotalCount,
        decimal CashAmount,
        int CashCount,
        decimal CardAmount,
        int CardCount,
        decimal EWalletBankAmount,
        int EWalletBankCount);
}
