using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;
using System.Diagnostics;

namespace db1.Services.Implementation
{
    public class PaymentService : IPaymentService
    {
        private readonly IPaymentRepository _paymentRepo;
        private readonly IReservationRepository _reservationRepo;
        private readonly ICurrentUser _currentUser;

        public PaymentService(IPaymentRepository paymentRepo, IReservationRepository reservationRepo, ICurrentUser currentUser)
        {
            _paymentRepo = paymentRepo;
            _reservationRepo = reservationRepo;
            _currentUser = currentUser;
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
