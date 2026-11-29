using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class ServiceCatalogService : IServiceCatalogService
    {
        private readonly IServiceCatalogRepository _catalogRepo;
        private readonly ICurrentUser _currentUser;

        public ServiceCatalogService(IServiceCatalogRepository catalogRepo, ICurrentUser currentUser)
        {
            _catalogRepo = catalogRepo;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<ServiceCatalogItem>>> ListAsync()
        {
            try
            {
                var list = await _catalogRepo.ListCatalogAsync();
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

        public async Task<ServiceResult<IReadOnlyList<ServiceAdminListItem>>> ListAdminAsync(string? search)
        {
            try
            {
                var list = await _catalogRepo.ListAdminAsync(search);
                return ServiceResult<IReadOnlyList<ServiceAdminListItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<ServiceAdminListItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<ServiceAdminListItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<ServiceCatalogItem>> GetByIdAsync(long serviceId)
        {
            try
            {
                var item = await _catalogRepo.GetByIdAsync(serviceId);
                if (item == null)
                    return ServiceResult<ServiceCatalogItem>.Fail("Service not found.");
                return ServiceResult<ServiceCatalogItem>.Ok(item);
            }
            catch (SqlException ex)
            {
                return ServiceResult<ServiceCatalogItem>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<ServiceCatalogItem>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> NameExistsAsync(string name, long? excludeId = null)
        {
            try
            {
                bool exists = await _catalogRepo.NameExistsAsync(name, excludeId);
                return ServiceResult<bool>.Ok(exists);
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

        public async Task<ServiceResult<long>> CreateAsync(CreateServiceRequest request)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.Admin)
                return ServiceResult<long>.Fail("Only administrators can create services.");

            string name = request.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
                return ServiceResult<long>.Fail("Service name is required.");

            if (name.Length > 80)
                return ServiceResult<long>.Fail("Service name cannot exceed 80 characters.");

            if (request.Price < 0.01m || request.Price > 99_999_999.99m)
                return ServiceResult<long>.Fail("Price must be between ₱0.01 and ₱99,999,999.99.");

            try
            {
                bool exists = await _catalogRepo.NameExistsAsync(name);
                if (exists)
                    return ServiceResult<long>.Fail("A service with this name already exists.");

                long id = await _catalogRepo.CreateAsync(name, request.Price);
                return ServiceResult<long>.Ok(id);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<long>.Fail("A service with this name already exists.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<long>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<long>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(UpdateServiceRequest request)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can edit services.");

            if (request.ServiceId <= 0)
                return ServiceResult<bool>.Fail("Invalid service ID.");

            string name = request.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
                return ServiceResult<bool>.Fail("Service name is required.");

            if (name.Length > 80)
                return ServiceResult<bool>.Fail("Service name cannot exceed 80 characters.");

            if (request.Price < 0.01m || request.Price > 99_999_999.99m)
                return ServiceResult<bool>.Fail("Price must be between ₱0.01 and ₱99,999,999.99.");

            try
            {
                var existing = await _catalogRepo.GetByIdAsync(request.ServiceId);
                if (existing == null)
                    return ServiceResult<bool>.Fail("Service not found.");

                bool exists = await _catalogRepo.NameExistsAsync(name, request.ServiceId);
                if (exists)
                    return ServiceResult<bool>.Fail("A service with this name already exists.");

                bool updated = await _catalogRepo.UpdateAsync(request.ServiceId, name, request.Price);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Service could not be updated.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail("A service with this name already exists.");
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

        public async Task<ServiceResult<bool>> DeleteAsync(long serviceId)
        {
            var role = _currentUser.User?.Role;
            if (role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can delete services.");

            try
            {
                var existing = await _catalogRepo.GetByIdAsync(serviceId);
                if (existing == null)
                    return ServiceResult<bool>.Fail("Service not found.");

                int usageCount = await _catalogRepo.GetUsageCountAsync(serviceId);
                if (usageCount > 0)
                    return ServiceResult<bool>.Fail($"This service is used in {usageCount} reservation(s) and cannot be deleted.");

                bool deleted = await _catalogRepo.DeleteAsync(serviceId);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Service could not be deleted.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                int usageCount = await _catalogRepo.GetUsageCountAsync(serviceId);
                return ServiceResult<bool>.Fail($"This service is used in {usageCount} reservation(s) and cannot be deleted.");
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
    }
}
