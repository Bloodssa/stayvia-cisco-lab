using db1.Data;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class ServiceRequestService : IServiceRequestService
    {
        private readonly ISqlConnectionFactory _factory;
        private readonly IReservationServiceLineRepository _lineRepo;
        private readonly IStayRepository _stayRepo;
        private readonly IHotelServiceRepository _serviceRepo;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _timeProvider;

        public ServiceRequestService(
            ISqlConnectionFactory factory,
            IReservationServiceLineRepository lineRepo,
            IStayRepository stayRepo,
            IHotelServiceRepository serviceRepo,
            ICurrentUser currentUser,
            TimeProvider timeProvider)
        {
            _factory = factory;
            _lineRepo = lineRepo;
            _stayRepo = stayRepo;
            _serviceRepo = serviceRepo;
            _currentUser = currentUser;
            _timeProvider = timeProvider;
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationServiceLineDto>>> GetByStatusAsync(string? status)
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyList<ReservationServiceLineDto>>.Fail("Only staff members can view service requests.");

            try
            {
                return ServiceResult<IReadOnlyList<ReservationServiceLineDto>>.Ok(await _lineRepo.GetByStatusAsync(status));
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ReservationServiceLineDto>>.Fail("Unable to load service requests right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyDictionary<string, int>>> GetStatusCountsAsync()
        {
            if (!IsStaff())
                return ServiceResult<IReadOnlyDictionary<string, int>>.Fail("Only staff members can view service request counts.");

            try
            {
                var all = await _lineRepo.GetByStatusAsync(null);
                var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [ServiceRequestStatuses.Pending] = all.Count(x => x.Status == ServiceRequestStatuses.Pending),
                    [ServiceRequestStatuses.Approved] = all.Count(x => x.Status == ServiceRequestStatuses.Approved),
                    [ServiceRequestStatuses.Declined] = all.Count(x => x.Status == ServiceRequestStatuses.Declined)
                };
                return ServiceResult<IReadOnlyDictionary<string, int>>.Ok(counts);
            }
            catch
            {
                return ServiceResult<IReadOnlyDictionary<string, int>>.Fail("Unable to load counts right now.");
            }
        }

        public async Task<ServiceResult<long>> RequestAsync(long reservationId, long serviceId, int quantity, string? notes = null)
        {
            var user = _currentUser.User;
            if (user is null)
                return ServiceResult<long>.Fail("Please log in to request a service.");

            if (quantity < 1 || quantity > 20)
                return ServiceResult<long>.Fail("Quantity must be between 1 and 20.");

            string? trimmedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (trimmedNotes is not null && trimmedNotes.Length > 255)
                return ServiceResult<long>.Fail("Notes must be 255 characters or fewer.");

            try
            {
                var res = await _stayRepo.GetDetailsAsync(reservationId);
                if (res is null)
                    return ServiceResult<long>.Fail("Reservation not found.");

                bool staff = IsStaff();
                if (!staff && res.UserId != user.UserId)
                    return ServiceResult<long>.Fail("Reservation not found.");

                if (res.Status is not (ReservationStatuses.Confirmed or ReservationStatuses.CheckedIn))
                    return ServiceResult<long>.Fail("Services can only be requested for confirmed or checked-in stays.");

                if (!staff)
                {
                    var existingLines = await _lineRepo.GetByReservationAsync(reservationId);
                    if (existingLines.Count(l => l.Status == ServiceRequestStatuses.Pending) >= 5)
                        return ServiceResult<long>.Fail("You already have 5 pending service requests for this stay. Wait for the front desk to review them or cancel one.");
                }

                var svc = await _serviceRepo.GetByIdAsync(serviceId);
                if (svc is null)
                    return ServiceResult<long>.Fail("Selected service not found.");

                var now = HotelTime.Now(_timeProvider);
                await using var conn = await _factory.CreateAndOpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
                try
                {
                    long id = await _lineRepo.AddAsync(new StayServiceLine
                    {
                        ReservationId = reservationId,
                        ServiceId = serviceId,
                        Quantity = quantity,
                        Subtotal = svc.Price * quantity,
                        Status = staff ? ServiceRequestStatuses.Approved : ServiceRequestStatuses.Pending,
                        RequestedAt = now,
                        Notes = trimmedNotes
                    }, conn, tx);

                    await tx.CommitAsync();
                    return ServiceResult<long>.Ok(id);
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to submit service request right now.");
            }
        }

        public async Task<ServiceResult<bool>> ApproveAsync(long reservationServiceId)
        {
            if (!IsStaff())
                return ServiceResult<bool>.Fail("Only staff members can approve service requests.");

            try
            {
                var line = await _lineRepo.GetByIdAsync(reservationServiceId);
                if (line is null)
                    return ServiceResult<bool>.Fail("Service request not found.");

                if (line.Status != ServiceRequestStatuses.Pending)
                    return ServiceResult<bool>.Fail("Only pending requests can be approved.");

                await _lineRepo.UpdateStatusAsync(reservationServiceId, ServiceRequestStatuses.Approved);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to approve request right now.");
            }
        }

        public async Task<ServiceResult<bool>> DeclineAsync(long reservationServiceId, string? reason = null)
        {
            if (!IsStaff())
                return ServiceResult<bool>.Fail("Only staff members can decline service requests.");

            string? trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            if (trimmedReason is not null && trimmedReason.Length > 255)
                return ServiceResult<bool>.Fail("Reason must be 255 characters or fewer.");

            try
            {
                var line = await _lineRepo.GetByIdAsync(reservationServiceId);
                if (line is null)
                    return ServiceResult<bool>.Fail("Service request not found.");

                if (line.Status != ServiceRequestStatuses.Pending)
                    return ServiceResult<bool>.Fail("Only pending requests can be declined.");

                await _lineRepo.UpdateStatusAsync(reservationServiceId, ServiceRequestStatuses.Declined, trimmedReason);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to decline request right now.");
            }
        }

        public async Task<ServiceResult<bool>> CancelRequestAsync(long reservationServiceId)
        {
            var user = _currentUser.User;
            if (user is null)
                return ServiceResult<bool>.Fail("Please log in to cancel a service request.");

            try
            {
                var line = await _lineRepo.GetByIdAsync(reservationServiceId);
                if (line is null)
                    return ServiceResult<bool>.Fail("Service request not found.");

                var res = await _stayRepo.GetDetailsAsync(line.ReservationId);
                if (res is null || (!IsStaff() && res.UserId != user.UserId))
                    return ServiceResult<bool>.Fail("Service request not found.");

                if (line.Status != ServiceRequestStatuses.Pending)
                    return ServiceResult<bool>.Fail("Only pending requests can be cancelled.");

                bool deleted = await _lineRepo.DeletePendingAsync(reservationServiceId);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Service request not found.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to cancel request right now.");
            }
        }

        private bool IsStaff() => _currentUser.User?.Role is UserRoles.Admin or UserRoles.FrontDesk;
    }
}
