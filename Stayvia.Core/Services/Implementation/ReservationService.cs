using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Implementation;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;
using System.Security.Cryptography;
using Stayvia.Core.Helpers;

namespace db1.Services.Implementation
{
    public class ReservationService : IReservationService
    {
        private readonly IReservationRepository _reservationRepo;
        private readonly IUserRepository _userRepo;
        private readonly IPasswordHasher _hasher;
        private readonly Data.ISqlConnectionFactory _factory;
        private readonly ICurrentUser _currentUser;

        public ReservationService(
            IReservationRepository reservationRepo,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ICurrentUser currentUser,
            Data.ISqlConnectionFactory factory)
        {
            _reservationRepo = reservationRepo;
            _userRepo = userRepo;
            _hasher = hasher;
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<ReservationListItem>>> ListAsync(string? search, string? status, string? paymentFilter = null, int limit = 200)
        {
            try
            {
                var list = await _reservationRepo.ListAsync(search, status, paymentFilter, limit);
                return ServiceResult<IReadOnlyList<ReservationListItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<ReservationListItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<ReservationListItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<ReservationDetailsDto>> GetDetailsAsync(long reservationId)
        {
            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                return details is null
                    ? ServiceResult<ReservationDetailsDto>.Fail("Reservation not found.")
                    : ServiceResult<ReservationDetailsDto>.Ok(details);
            }
            catch (SqlException ex)
            {
                return ServiceResult<ReservationDetailsDto>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<ReservationDetailsDto>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<ReservationSummary>> CreateAsync(CreateReservationRequest request)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<ReservationSummary>.Fail("Only Front Desk staff or Admins can create reservations for guests.");

            if (request.GuestUserId <= 0)
                return ServiceResult<ReservationSummary>.Fail("Please select a guest.");
            if (request.RoomId <= 0)
                return ServiceResult<ReservationSummary>.Fail("Please select a room.");
            if (request.CheckInDate.Date < DateTime.Today)
                return ServiceResult<ReservationSummary>.Fail("Check-in date cannot be in the past.");
            if (request.CheckOutDate.Date <= request.CheckInDate.Date)
                return ServiceResult<ReservationSummary>.Fail("Check-out must be after check-in.");

            int nights = (request.CheckOutDate.Date - request.CheckInDate.Date).Days;
            if (nights > 30)
                return ServiceResult<ReservationSummary>.Fail("Stay may not exceed 30 nights.");

            if (request.Services.Count > 0)
            {
                var uniqueIds = request.Services.Select(s => s.ServiceId).Distinct().ToList();
                if (uniqueIds.Count != request.Services.Count)
                    return ServiceResult<ReservationSummary>.Fail("Duplicate services detected.");
                foreach (var svc in request.Services)
                {
                    if (svc.Quantity < 1 || svc.Quantity > 20)
                        return ServiceResult<ReservationSummary>.Fail("Service quantity must be between 1 and 20.");
                }
            }

            try
            {
                var guest = await _userRepo.GetByIdAsync(request.GuestUserId);
                if (guest is null) return ServiceResult<ReservationSummary>.Fail("Selected guest not found.");
                if (guest.Role != UserRoles.Guest) return ServiceResult<ReservationSummary>.Fail("The selected user is not a Guest.");

                var pricingResult = await ComputePricingAsync(request.RoomId, request.CheckInDate, request.CheckOutDate, request.Services);
                if (!pricingResult.Success)
                    return ServiceResult<ReservationSummary>.Fail(pricingResult.Error!);

                decimal totalAmount = pricingResult.Value!.RoomTotal + pricingResult.Value!.ServicesTotal;

                long reservationId = await _reservationRepo.CreateAsync(
                    request.GuestUserId,
                    request.RoomId,
                    request.CheckInDate,
                    request.CheckOutDate,
                    totalAmount,
                    "Confirmed",
                    request.Services);

                var summary = new ReservationSummary(
                    reservationId,
                    guest.FullName,
                    $"Room {request.RoomId}",
                    request.CheckInDate,
                    request.CheckOutDate,
                    totalAmount,
                    "Confirmed");

                return ServiceResult<ReservationSummary>.Ok(summary);
            }
            catch (InvalidOperationException ex) when (ex.Message == "OVERLAP")
            {
                return ServiceResult<ReservationSummary>.Fail("This room was just booked for those dates. Please pick another.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<ReservationSummary>.Fail("A referenced record (guest or room) no longer exists.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<ReservationSummary>.Fail("Duplicate record detected. Please try again.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<ReservationSummary>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<ReservationSummary>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(UpdateReservationRequest request)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can edit reservations.");

            if (request.CheckOutDate.Date <= request.CheckInDate.Date)
                return ServiceResult<bool>.Fail("Check-out date must be after check-in date.");

            int nights = (request.CheckOutDate.Date - request.CheckInDate.Date).Days;
            if (nights > 30)
                return ServiceResult<bool>.Fail("Stay duration cannot exceed 30 nights.");

            if (request.Services.Count > 0)
            {
                var uniqueIds = request.Services.Select(s => s.ServiceId).Distinct().ToList();
                if (uniqueIds.Count != request.Services.Count)
                    return ServiceResult<bool>.Fail("Duplicate services detected.");
                foreach (var svc in request.Services)
                {
                    if (svc.Quantity < 1 || svc.Quantity > 20)
                        return ServiceResult<bool>.Fail("Service quantity must be between 1 and 20.");
                }
            }

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(request.ReservationId);
                if (existing == null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (existing.Status == "CheckedOut" || existing.Status == "Cancelled")
                    return ServiceResult<bool>.Fail($"Reservations with status '{existing.Status}' cannot be edited.");

                if (existing.Status == "CheckedIn")
                {
                    // For CheckedIn, room and check-in date cannot be changed
                    if (existing.RoomId != request.RoomId)
                        return ServiceResult<bool>.Fail("Cannot change room for an active check-in.");
                    if (existing.CheckInDate.Date != request.CheckInDate.Date)
                        return ServiceResult<bool>.Fail("Cannot change check-in date for an active check-in.");
                }

                // Compute new total on server
                var pricingResult = await ComputePricingAsync(request.RoomId, request.CheckInDate, request.CheckOutDate, request.Services);
                if (!pricingResult.Success)
                    return ServiceResult<bool>.Fail(pricingResult.Error!);

                decimal newTotal = pricingResult.Value!.RoomTotal + pricingResult.Value!.ServicesTotal;

                if (newTotal < existing.AmountPaid)
                    return ServiceResult<bool>.Fail($"New total ({CurrencyFormatter.Format(newTotal)}) is lower than the {CurrencyFormatter.Format(existing.AmountPaid)} already paid. Adjust the payments first.");

                bool updated = await _reservationRepo.UpdateAsync(request, newTotal);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Reservation could not be updated.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "OVERLAP")
            {
                return ServiceResult<bool>.Fail("The selected room is not available for those dates. Please pick another.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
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

        public async Task<ServiceResult<bool>> ConfirmAsync(long reservationId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can confirm reservations.");

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (existing == null) return ServiceResult<bool>.Fail("Reservation not found.");
                if (existing.Status != "Pending") return ServiceResult<bool>.Fail($"Only pending reservations can be confirmed. Current status: {existing.Status}.");

                bool ok = await _reservationRepo.ChangeStatusAsync(reservationId, "Pending", "Confirmed");
                return ok ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Fail("Could not confirm reservation.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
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

        public async Task<ServiceResult<bool>> CheckInAsync(long reservationId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can check in guests.");

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (existing == null) return ServiceResult<bool>.Fail("Reservation not found.");
                if (existing.Status != "Confirmed") return ServiceResult<bool>.Fail($"Only confirmed reservations can be checked in. Current status: {existing.Status}.");

                if (existing.CheckInDate.Date > DateTime.Today)
                    return ServiceResult<bool>.Fail($"Check-in is only allowed on or after the scheduled check-in date ({existing.CheckInDate:yyyy-MM-dd}).");

                await using var conn = await _factory.CreateAndOpenAsync();
                var repo = (ReservationRepository)_reservationRepo;
                var roomStatus = await repo.GetRoomStatusAsync(existing.RoomId, conn);

                if (roomStatus == "Maintenance")
                    return ServiceResult<bool>.Fail("Assigned room is currently under Maintenance. Please reassign or wait for maintenance to finish.");

                bool ok = await _reservationRepo.ChangeStatusAsync(reservationId, "Confirmed", "CheckedIn", "Occupied", existing.RoomId);
                return ok ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Fail("Could not check in reservation.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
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

        public async Task<ServiceResult<bool>> CheckOutAsync(long reservationId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can check out guests.");

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (existing == null) return ServiceResult<bool>.Fail("Reservation not found.");
                if (existing.Status != "CheckedIn") return ServiceResult<bool>.Fail($"Only checked-in reservations can be checked out. Current status: {existing.Status}.");

                bool ok = await _reservationRepo.ChangeStatusAsync(reservationId, "CheckedIn", "CheckedOut", "Vacant", existing.RoomId);
                return ok ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Fail("Could not check out reservation.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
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

        public async Task<ServiceResult<bool>> CancelAsync(long reservationId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can cancel reservations.");

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (existing == null) return ServiceResult<bool>.Fail("Reservation not found.");

                if (existing.Status == "Cancelled")
                    return ServiceResult<bool>.Fail("This reservation is already cancelled.");
                if (existing.Status == "CheckedIn" || existing.Status == "CheckedOut")
                    return ServiceResult<bool>.Fail($"Cannot cancel a reservation with status '{existing.Status}'.");

                bool ok = await _reservationRepo.ChangeStatusAsync(reservationId, existing.Status, "Cancelled");
                return ok ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Fail("Could not cancel reservation.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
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

        public async Task<ServiceResult<bool>> DeleteAsync(long reservationId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can delete reservations.");

            try
            {
                var existing = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (existing == null) return ServiceResult<bool>.Fail("Reservation not found.");

                if (existing.Status != "Pending" && existing.Status != "Cancelled")
                    return ServiceResult<bool>.Fail("Only pending or cancelled reservations can be deleted.");

                int paymentCount = await _reservationRepo.GetPaymentCountAsync(reservationId);
                if (paymentCount > 0)
                    return ServiceResult<bool>.Fail("Reservations with payments cannot be deleted. Cancel it instead.");

                bool ok = await _reservationRepo.DeleteAsync(reservationId);
                return ok ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Fail("Could not delete reservation.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("This reservation has related financial records and cannot be deleted.");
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

        public async Task<ServiceResult<decimal>> RecalculateTotalAsync(long reservationId)
        {
            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (details == null) return ServiceResult<decimal>.Fail("Reservation not found.");

                var serviceLines = details.Services.Select(s => new ReservationServiceLine(s.ServiceId, s.Quantity)).ToList();
                var pricing = await ComputePricingAsync(details.RoomId, details.CheckInDate, details.CheckOutDate, serviceLines);
                if (!pricing.Success) return ServiceResult<decimal>.Fail(pricing.Error!);

                decimal total = pricing.Value!.RoomTotal + pricing.Value!.ServicesTotal;
                await _reservationRepo.RecalculateTotalAsync(reservationId, total);
                return ServiceResult<decimal>.Ok(total);
            }
            catch (SqlException ex)
            {
                return ServiceResult<decimal>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<decimal>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> AddServiceAsync(long reservationId, long serviceId, int quantity)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can add services.");

            if (quantity < 1 || quantity > 20)
                return ServiceResult<bool>.Fail("Service quantity must be between 1 and 20.");

            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (details == null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (details.Status == "CheckedOut" || details.Status == "Cancelled")
                    return ServiceResult<bool>.Fail("Services can't be changed on a checked-out or cancelled reservation.");

                var pricingRes = await ComputePricingAsync(details.RoomId, details.CheckInDate, details.CheckOutDate, Array.Empty<ReservationServiceLine>());
                if (!pricingRes.Success)
                    return ServiceResult<bool>.Fail(pricingRes.Error!);

                decimal roomTotal = pricingRes.Value!.RoomTotal;
                await _reservationRepo.AddReservationServiceAsync(reservationId, serviceId, quantity, roomTotal);
                return ServiceResult<bool>.Ok(true);
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("PAYMENT_CONFLICT:"))
            {
                var parts = ex.Message.Split(':');
                decimal newTotal = decimal.Parse(parts[1]);
                decimal paid = decimal.Parse(parts[2]);
                return ServiceResult<bool>.Fail($"New total ({CurrencyFormatter.Format(newTotal)}) would be lower than the {CurrencyFormatter.Format(paid)} already paid. Adjust the payments first.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "MAX_QTY_EXCEEDED")
            {
                return ServiceResult<bool>.Fail("Adding this service would exceed the maximum quantity of 20.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "INVALID_QTY")
            {
                return ServiceResult<bool>.Fail("Service quantity must be between 1 and 20.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "SERVICE_NOT_FOUND")
            {
                return ServiceResult<bool>.Fail("The selected service was not found in the catalog.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("A referenced record no longer exists.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail("Duplicate service record detected.");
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

        public async Task<ServiceResult<bool>> UpdateServiceQuantityAsync(long reservationId, long reservationServiceId, int newQuantity)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can update services.");

            if (newQuantity < 1 || newQuantity > 20)
                return ServiceResult<bool>.Fail("Service quantity must be between 1 and 20.");

            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (details == null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (details.Status == "CheckedOut" || details.Status == "Cancelled")
                    return ServiceResult<bool>.Fail("Services can't be changed on a checked-out or cancelled reservation.");

                var pricingRes = await ComputePricingAsync(details.RoomId, details.CheckInDate, details.CheckOutDate, Array.Empty<ReservationServiceLine>());
                if (!pricingRes.Success)
                    return ServiceResult<bool>.Fail(pricingRes.Error!);

                decimal roomTotal = pricingRes.Value!.RoomTotal;
                await _reservationRepo.UpdateReservationServiceQuantityAsync(reservationId, reservationServiceId, newQuantity, roomTotal);
                return ServiceResult<bool>.Ok(true);
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("PAYMENT_CONFLICT:"))
            {
                var parts = ex.Message.Split(':');
                decimal newTotal = decimal.Parse(parts[1]);
                decimal paid = decimal.Parse(parts[2]);
                return ServiceResult<bool>.Fail($"New total ({CurrencyFormatter.Format(newTotal)}) would be lower than the {CurrencyFormatter.Format(paid)} already paid. Adjust the payments first.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "INVALID_QTY")
            {
                return ServiceResult<bool>.Fail("Service quantity must be between 1 and 20.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("A referenced record no longer exists.");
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

        public async Task<ServiceResult<bool>> RemoveServiceAsync(long reservationId, long reservationServiceId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.FrontDesk && role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only Front Desk staff or Admins can remove services.");

            try
            {
                var details = await _reservationRepo.GetDetailsByIdAsync(reservationId);
                if (details == null)
                    return ServiceResult<bool>.Fail("Reservation not found.");

                if (details.Status == "CheckedOut" || details.Status == "Cancelled")
                    return ServiceResult<bool>.Fail("Services can't be changed on a checked-out or cancelled reservation.");

                var pricingRes = await ComputePricingAsync(details.RoomId, details.CheckInDate, details.CheckOutDate, Array.Empty<ReservationServiceLine>());
                if (!pricingRes.Success)
                    return ServiceResult<bool>.Fail(pricingRes.Error!);

                decimal roomTotal = pricingRes.Value!.RoomTotal;
                await _reservationRepo.RemoveReservationServiceAsync(reservationId, reservationServiceId, roomTotal);
                return ServiceResult<bool>.Ok(true);
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("PAYMENT_CONFLICT:"))
            {
                var parts = ex.Message.Split(':');
                decimal newTotal = decimal.Parse(parts[1]);
                decimal paid = decimal.Parse(parts[2]);
                return ServiceResult<bool>.Fail($"New total ({CurrencyFormatter.Format(newTotal)}) would be lower than the {CurrencyFormatter.Format(paid)} already paid. Adjust the payments first.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "STALE_STATUS")
            {
                return ServiceResult<bool>.Fail("This reservation was changed by someone else. Reload and try again.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("A referenced record no longer exists.");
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

        public async Task<ServiceResult<PricingResult>> ComputePricingAsync(
            long roomId, DateTime checkIn, DateTime checkOut,
            IReadOnlyList<ReservationServiceLine> services)
        {
            if (checkOut.Date <= checkIn.Date)
                return ServiceResult<PricingResult>.Fail("Check-out must be after check-in.");
            try
            {
                await using var conn = await _factory.CreateAndOpenAsync();
                var repo = (ReservationRepository)_reservationRepo;

                var rates = await repo.GetRoomRatesAsync(roomId, conn);
                if (rates is null) return ServiceResult<PricingResult>.Fail("Room not found.");

                var seasonalRates = await repo.GetSeasonalRatesForTypeAsync(rates.Value.RoomTypeId, conn);
                var servicePrices = services.Count > 0
                    ? await repo.GetServicePricesAsync(services.Select(s => s.ServiceId), conn)
                    : new Dictionary<long, decimal>();

                int nights = (checkOut.Date - checkIn.Date).Days;
                var breakdown = new List<NightlyBreakdownItem>();
                decimal roomTotal = 0m;

                for (int i = 0; i < nights; i++)
                {
                    var night = checkIn.Date.AddDays(i);
                    bool isWeekend = night.DayOfWeek == DayOfWeek.Friday
                                  || night.DayOfWeek == DayOfWeek.Saturday
                                  || night.DayOfWeek == DayOfWeek.Sunday;
                    decimal baseRate = isWeekend ? rates.Value.WeekEnd : rates.Value.WeekDay;

                    decimal multiplier = 1m;
                    string? seasonLabel = null;
                    foreach (var sr in seasonalRates)
                    {
                        if (night >= sr.Start.Date && night <= sr.End.Date && sr.Multiplier > multiplier)
                        {
                            multiplier = sr.Multiplier;
                            seasonLabel = sr.Name;
                        }
                    }

                    decimal nightRate = Math.Round(baseRate * multiplier, 2, MidpointRounding.AwayFromZero);
                    roomTotal += nightRate;
                    breakdown.Add(new NightlyBreakdownItem(night, nightRate, seasonLabel, multiplier));
                }
                roomTotal = Math.Round(roomTotal, 2, MidpointRounding.AwayFromZero);

                decimal servicesTotal = 0m;
                foreach (var svc in services)
                {
                    if (servicePrices.TryGetValue(svc.ServiceId, out decimal price))
                        servicesTotal += price * svc.Quantity;
                }
                servicesTotal = Math.Round(servicesTotal, 2, MidpointRounding.AwayFromZero);

                return ServiceResult<PricingResult>.Ok(new PricingResult(roomTotal, servicesTotal, breakdown));
            }
            catch (SqlException ex)
            {
                return ServiceResult<PricingResult>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<PricingResult>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<IReadOnlyList<AvailableRoomItem>>> GetAvailableRoomsAsync(DateTime checkIn, DateTime checkOut, long? excludeReservationId = null)
        {
            if (checkOut.Date <= checkIn.Date)
                return ServiceResult<IReadOnlyList<AvailableRoomItem>>.Fail("Check-out must be after check-in.");
            try
            {
                var rooms = await _reservationRepo.GetAvailableRoomsAsync(checkIn, checkOut, excludeReservationId);
                return ServiceResult<IReadOnlyList<AvailableRoomItem>>.Ok(rooms);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<AvailableRoomItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<AvailableRoomItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<IReadOnlyList<ServiceCatalogItem>>> GetServicesAsync()
        {
            try
            {
                var list = await _reservationRepo.GetServicesAsync();
                return ServiceResult<IReadOnlyList<ServiceCatalogItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<ServiceCatalogItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<ServiceCatalogItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<IReadOnlyList<GuestListItem>>> GetGuestsAsync(string? search)
        {
            try
            {
                var list = await _reservationRepo.GetGuestsAsync(search);
                return ServiceResult<IReadOnlyList<GuestListItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<GuestListItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<GuestListItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<GuestListItem>> CreateWalkInGuestAsync(CreateWalkInGuestRequest request)
        {
            var firstName = request.FirstName.Trim();
            var lastName = request.LastName.Trim();
            var email = request.Email.Trim().ToLowerInvariant();
            var contact = request.ContactNumber.Trim();
            var address = request.Address is not null && !AddressHelper.IsEmpty(request.Address)
                ? AddressHelper.Normalize(request.Address)
                : null;

            if (firstName.Length == 0 || firstName.Length > 50)
                return ServiceResult<GuestListItem>.Fail("First name is required (max 50 characters).");
            if (lastName.Length == 0 || lastName.Length > 50)
                return ServiceResult<GuestListItem>.Fail("Last name is required (max 50 characters).");
            if (string.IsNullOrWhiteSpace(email) || email.Length > 255)
                return ServiceResult<GuestListItem>.Fail("Please enter a valid email address.");
            if (contact.Length == 0 || contact.Length > 25)
                return ServiceResult<GuestListItem>.Fail("Contact number is required (max 25 characters).");

            try
            {
                if (await _userRepo.EmailExistsAsync(email))
                    return ServiceResult<GuestListItem>.Fail("An account with that email already exists.");

                string baseUsername = $"walkin_{DateTime.UtcNow:yyyyMMddHHmmssfff}";
                string username = baseUsername;
                int attempt = 0;
                while (await _userRepo.UsernameExistsAsync(username))
                {
                    attempt++;
                    username = $"{baseUsername}_{attempt}";
                }

                string randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
                string hashedPassword = _hasher.Hash(randomPassword);

                var user = new User
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Username = username,
                    Email = email,
                    Password = hashedPassword,
                    Role = UserRoles.Guest,
                    ContactNumber = contact,
                    Address = address
                };

                long userId = await _userRepo.CreateAsync(user);
                var guest = new GuestListItem(userId, user.FullName, username, email, contact);
                return ServiceResult<GuestListItem>.Ok(guest);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<GuestListItem>.Fail("That email or username is already registered.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<GuestListItem>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<GuestListItem>.Fail(ex.Message);
            }
        }
    }
}
