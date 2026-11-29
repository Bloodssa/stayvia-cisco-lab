using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;
using System.Diagnostics;
using System.Globalization;

namespace db1.Services.Implementation
{
    public class PaymentService : IPaymentService
    {
        private static readonly CultureInfo PhCulture = CultureInfo.GetCultureInfo("en-PH");

        private readonly IPaymentRepository _paymentRepo;
        private readonly IReservationRepository _reservationRepo;
        private readonly IStayRepository _stayRepo;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _timeProvider;

        public PaymentService(
            IPaymentRepository paymentRepo,
            IReservationRepository reservationRepo,
            IStayRepository stayRepo,
            ICurrentUser currentUser,
            TimeProvider timeProvider)
        {
            _paymentRepo = paymentRepo;
            _reservationRepo = reservationRepo;
            _stayRepo = stayRepo;
            _currentUser = currentUser;
            _timeProvider = timeProvider;
        }

        public async Task<ServiceResult<IReadOnlyList<PaymentListItem>>> GetByReservationIdAsync(long reservationId)
        {
            try
            {
                var list = await _paymentRepo.GetByReservationIdAsync(reservationId);
                return ServiceResult<IReadOnlyList<PaymentListItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<PaymentListItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<PaymentListItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<PaymentListItem>> AddAsync(AddPaymentRequest request)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<PaymentListItem>.Fail("Only Front Desk staff or Admins can record payments.");

            if (request.ReservationId <= 0)
                return ServiceResult<PaymentListItem>.Fail("Invalid reservation ID.");

            if (string.IsNullOrWhiteSpace(request.PaymentName))
                return ServiceResult<PaymentListItem>.Fail("Payment label/name is required.");

            if (request.PaymentName.Trim().Length > 100)
                return ServiceResult<PaymentListItem>.Fail("Payment name cannot exceed 100 characters.");

            string method = PaymentMethods.FromDisplayLabel(request.PaymentMethod);
            if (!PaymentMethods.All.Contains(method))
                return ServiceResult<PaymentListItem>.Fail($"Invalid payment method. Allowed values: {string.Join(", ", PaymentMethods.All)}.");

            if (request.Amount <= 0)
                return ServiceResult<PaymentListItem>.Fail("Payment amount must be greater than zero.");

            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(request.ReservationId);
                if (details == null)
                    return ServiceResult<PaymentListItem>.Fail("Reservation not found.");

                if (details.Status == "Cancelled")
                    return ServiceResult<PaymentListItem>.Fail("Cannot accept payments for a cancelled reservation.");

                decimal currentPaid = await _paymentRepo.GetTotalPaidAsync(request.ReservationId);
                decimal balance = details.TotalAmount - currentPaid;

                if (balance <= 0)
                    return ServiceResult<PaymentListItem>.Fail("This reservation is already fully paid.");

                if (request.Amount > balance)
                    return ServiceResult<PaymentListItem>.Fail($"Amount exceeds the remaining balance of balance.");

                long paymentId = await _paymentRepo.AddAsync(request.ReservationId, request.PaymentName.Trim(), method, request.Amount);
                var payment = await _paymentRepo.GetByIdAsync(paymentId);
                if (payment == null)
                    return ServiceResult<PaymentListItem>.Fail("Payment recorded, but unable to retrieve record.");

                return ServiceResult<PaymentListItem>.Ok(payment);
            }
            catch (SqlException ex)
            {
                return ServiceResult<PaymentListItem>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<PaymentListItem>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long paymentId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can delete payment records.");

            try
            {
                var payment = await _paymentRepo.GetByIdAsync(paymentId);
                if (payment == null)
                    return ServiceResult<bool>.Fail("Payment not found.");

                // Log deletion to Debug output explaining that no audit table exists in the current schema
                Debug.WriteLine($"[PAYMENT AUDIT] Payment ID {paymentId} of {payment.AmountPaid} for Reservation #{payment.ReservationId} deleted by Admin '{_currentUser.User?.Username ?? "Unknown"}' on {DateTime.Now:yyyy-MM-dd HH:mm:ss}. (No dedicated audit table exists in schema).");

                bool deleted = await _paymentRepo.DeleteAsync(paymentId);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Payment could not be deleted.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<bool>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<bool>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<long>> RecordAsync(long reservationId, string type, string method, decimal amount, DateOnly date)
        {
            var role = _currentUser.User?.Role;
            if (role is not (UserRoles.FrontDesk or UserRoles.Admin))
                return ServiceResult<long>.Fail("Only staff members can record payments.");

            if (reservationId <= 0)
                return ServiceResult<long>.Fail("Reservation not found.");

            if (!PaymentTypes.All.Contains(type))
                return ServiceResult<long>.Fail("Please choose a valid payment type.");

            if (!PaymentMethods.All.Contains(method))
                return ServiceResult<long>.Fail("Please choose a valid payment method.");

            var today = HotelTime.Today(_timeProvider);
            if (date > today)
                return ServiceResult<long>.Fail("Payment date cannot be in the future.");

            if (amount < 0.01m || decimal.Round(amount, 2) != amount)
                return ServiceResult<long>.Fail("Amount must be at least ₱0.01 with at most 2 decimal places.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<long>.Fail("Reservation not found.");

                if (res.Status is ReservationStatuses.Pending or ReservationStatuses.Cancelled)
                    return ServiceResult<long>.Fail("Payments can only be recorded for confirmed, checked-in, or checked-out reservations.");

                if (res.Balance <= 0)
                    return ServiceResult<long>.Fail("This reservation has no remaining balance.");

                if (amount > res.Balance)
                    return ServiceResult<long>.Fail($"Amount can't be more than the balance of ₱{res.Balance.ToString("N2", PhCulture)}.");

                if (type == PaymentTypes.Final && amount != res.Balance)
                    return ServiceResult<long>.Fail($"Final payment must equal the remaining balance of ₱{res.Balance.ToString("N2", PhCulture)}.");

                var paymentDate = date == today ? HotelTime.Now(_timeProvider) : date.ToDateTime(TimeOnly.MinValue);
                long id = await _paymentRepo.AddWithDateAsync(reservationId, type, method, paymentDate, amount);
                return ServiceResult<long>.Ok(id);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<long>.Fail("One or more payment values are invalid.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to record payment right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeletePaymentAsync(long paymentId)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can delete payment records.");

            try
            {
                var payment = await _paymentRepo.GetByIdAsync(paymentId);
                if (payment is null)
                    return ServiceResult<bool>.Fail("Payment not found.");

                var res = await _stayRepo.GetDetailsAsync(payment.ReservationId);
                if (res is not null && res.Status == ReservationStatuses.CheckedOut)
                    return ServiceResult<bool>.Fail("Payments cannot be deleted from checked-out reservations.");

                bool deleted = await _paymentRepo.DeleteAsync(paymentId);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Payment not found.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to delete payment right now.");
            }
        }

        public async Task<ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>> ListAsync(
            string? search,
            string? method,
            DateTime? fromDate,
            DateTime? toExclusiveDate,
            int limit = 200)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>.Fail("Only Front Desk staff or Admins can view payments.");

            try
            {
                string? rawMethod = !string.IsNullOrWhiteSpace(method) && !method.StartsWith("All", StringComparison.OrdinalIgnoreCase)
                    ? PaymentMethods.FromDisplayLabel(method)
                    : null;

                var result = await _paymentRepo.ListAsync(search, rawMethod, fromDate, toExclusiveDate, limit);
                return ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>.Ok(result);
            }
            catch (SqlException ex)
            {
                return ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<(IReadOnlyList<PaymentAdminListItem> Items, int TotalCount)>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<PaymentSummaryAggregate>> GetSummaryAsync(
            string? search,
            DateTime? fromDate, 
            DateTime? toExclusiveDate)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<PaymentSummaryAggregate>.Fail("Only Front Desk staff or Admins can view payments.");

            try
            {
                var summary = await _paymentRepo.GetSummaryAsync(search, fromDate, toExclusiveDate);
                return ServiceResult<PaymentSummaryAggregate>.Ok(summary);
            }
            catch (SqlException ex)
            {
                return ServiceResult<PaymentSummaryAggregate>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<PaymentSummaryAggregate>.Fail(ex.Message);
            }
        }
    }
}
