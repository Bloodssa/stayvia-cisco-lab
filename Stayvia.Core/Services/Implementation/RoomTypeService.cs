using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class RoomTypeService : IRoomTypeService
    {
        private readonly IRoomTypeRepository _roomTypeRepository;
        private readonly ICurrentUser _currentUser;

        public RoomTypeService(IRoomTypeRepository roomTypeRepository, ICurrentUser currentUser)
        {
            _roomTypeRepository = roomTypeRepository;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<RoomType>>> GetAllAsync()
        {
            if (!IsAdmin())
                return ServiceResult<IReadOnlyList<RoomType>>.Fail("You do not have permission to view room types.");

            try
            {
                var list = await _roomTypeRepository.GetAllAsync();
                return ServiceResult<IReadOnlyList<RoomType>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<RoomType>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<RoomType>>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        public async Task<ServiceResult<RoomType>> GetByIdAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<RoomType>.Fail("You do not have permission to view room types.");

            try
            {
                var roomType = await _roomTypeRepository.GetByIdAsync(id);
                if (roomType is null)
                    return ServiceResult<RoomType>.Fail("Room type not found.");

                return ServiceResult<RoomType>.Ok(roomType);
            }
            catch (SqlException ex)
            {
                return ServiceResult<RoomType>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<RoomType>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        public async Task<ServiceResult<RoomType>> CreateAsync(CreateRoomTypeRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<RoomType>.Fail("You do not have permission to manage room types.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = Validate(trimmedName, request.BaseWeekDayRate, request.BaseWeekEndRate, request.MaxOccupancy);
            if (validationError is not null)
                return ServiceResult<RoomType>.Fail(validationError);

            try
            {
                if (await _roomTypeRepository.NameExistsAsync(trimmedName))
                    return ServiceResult<RoomType>.Fail("A room type with this name already exists.");

                var roomType = new RoomType
                {
                    Name = trimmedName,
                    BaseWeekDayRate = request.BaseWeekDayRate,
                    BaseWeekEndRate = request.BaseWeekEndRate,
                    MaxOccupancy = request.MaxOccupancy
                };

                roomType.RoomTypeId = await _roomTypeRepository.CreateAsync(roomType);
                return ServiceResult<RoomType>.Ok(roomType);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<RoomType>.Fail("A room type with this name already exists.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<RoomType>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<RoomType>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(UpdateRoomTypeRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("You do not have permission to manage room types.");

            if (request.RoomTypeId <= 0)
                return ServiceResult<bool>.Fail("Invalid room type ID.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = Validate(trimmedName, request.BaseWeekDayRate, request.BaseWeekEndRate, request.MaxOccupancy);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                var existing = await _roomTypeRepository.GetByIdAsync(request.RoomTypeId);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Room type not found.");

                if (await _roomTypeRepository.NameExistsAsync(trimmedName, request.RoomTypeId))
                    return ServiceResult<bool>.Fail("A room type with this name already exists.");

                var roomType = new RoomType
                {
                    RoomTypeId = request.RoomTypeId,
                    Name = trimmedName,
                    BaseWeekDayRate = request.BaseWeekDayRate,
                    BaseWeekEndRate = request.BaseWeekEndRate,
                    MaxOccupancy = request.MaxOccupancy
                };

                bool updated = await _roomTypeRepository.UpdateAsync(roomType);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room type update failed.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail("A room type with this name already exists.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<bool>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<bool>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("You do not have permission to manage room types.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Invalid room type ID.");

            try
            {
                var existing = await _roomTypeRepository.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Room type not found.");

                bool deleted = await _roomTypeRepository.DeleteAsync(id);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room type delete failed.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("This room type is in use and cannot be deleted.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<bool>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<bool>.Fail($"An unexpected error occurred: {ex.Message}");
            }
        }

        private bool IsAdmin() => _currentUser.User?.Role == UserRoles.Admin;

        private static string? Validate(string name, decimal weekdayRate, decimal weekendRate, byte maxOccupancy)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Room type name is required.";

            if (name.Length > 60)
                return "Room type name must not exceed 60 characters.";

            if (weekdayRate < 0)
                return "Weekday base rate must be greater than or equal to 0.";

            if (weekendRate < 0)
                return "Weekend base rate must be greater than or equal to 0.";

            if (maxOccupancy < 1)
                return "Maximum capacity must be at least 1 guest.";

            return null;
        }
    }
}

