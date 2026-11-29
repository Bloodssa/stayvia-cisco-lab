using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class HotelServiceService : IHotelServiceService
    {
        private const decimal MaxPrice = 99_999_999.99m;
        private readonly IHotelServiceRepository _repo;
        private readonly ICurrentUser _currentUser;

        public HotelServiceService(IHotelServiceRepository repo, ICurrentUser currentUser)
        {
            _repo = repo;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<ServiceListItem>>> GetAllAsync()
        {
            try
            {
                var list = await _repo.GetAllAsync();
                return ServiceResult<IReadOnlyList<ServiceListItem>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<ServiceListItem>>.Fail("Unable to load services right now. Please try again.");
            }
        }

        public async Task<ServiceResult<Service>> GetByIdAsync(long id)
        {
            if (id <= 0)
                return ServiceResult<Service>.Fail("Service not found.");

            try
            {
                var svc = await _repo.GetByIdAsync(id);
                return svc is null
                    ? ServiceResult<Service>.Fail("Service not found.")
                    : ServiceResult<Service>.Ok(svc);
            }
            catch
            {
                return ServiceResult<Service>.Fail("Unable to load the service right now. Please try again.");
            }
        }

        public async Task<ServiceResult<long>> CreateAsync(SaveServiceRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<long>.Fail("Only administrators can manage services.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = Validate(trimmedName, request.Price);
            if (validationError is not null)
                return ServiceResult<long>.Fail(validationError);

            try
            {
                if (await _repo.NameExistsAsync(trimmedName))
                    return ServiceResult<long>.Fail($"A service named '{trimmedName}' already exists.");

                long id = await _repo.CreateAsync(new Service
                {
                    Name = trimmedName,
                    Price = request.Price
                });
                return ServiceResult<long>.Ok(id);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<long>.Fail($"A service named '{trimmedName}' already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<long>.Fail("Price must be greater than ₱0.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to create the service right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(long id, SaveServiceRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage services.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Service not found.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = Validate(trimmedName, request.Price);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                var existing = await _repo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Service not found.");

                if (await _repo.NameExistsAsync(trimmedName, id))
                    return ServiceResult<bool>.Fail($"A service named '{trimmedName}' already exists.");

                bool updated = await _repo.UpdateAsync(new Service
                {
                    ServiceId = id,
                    Name = trimmedName,
                    Price = request.Price
                });

                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Service not found.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail($"A service named '{trimmedName}' already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("Price must be greater than ₱0.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to save changes right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage services.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Service not found.");

            try
            {
                var existing = await _repo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Service not found.");

                int usageCount = await _repo.CountUsageAsync(id);
                if (usageCount > 0)
                    return ServiceResult<bool>.Fail($"Can't delete '{existing.Name}' because it's on {usageCount} reservation(s).");

                bool deleted = await _repo.DeleteAsync(id);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Service not found.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("This service is in use on reservations and cannot be deleted.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to delete the service right now. Please try again.");
            }
        }

        private bool IsAdmin() => _currentUser.User?.Role == UserRoles.Admin;

        private static string? Validate(string name, decimal price)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Service name is required.";

            if (name.Length < 2 || name.Length > 80)
                return "Service name must be between 2 and 80 characters.";

            if (price < 0.01m || price > MaxPrice)
                return "Price must be between ₱0.01 and ₱99,999,999.99.";

            if (decimal.Round(price, 2) != price)
                return "Price can have at most 2 decimal places.";

            return null;
        }
    }
}

