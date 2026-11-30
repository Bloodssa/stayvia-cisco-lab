using System.Text.RegularExpressions;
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
    public class RoomTypeService : IRoomTypeService
    {
        private const decimal MaxRate = 99_999_999.99m;
        private readonly IRoomTypeRepository _roomTypeRepository;
        private readonly ICurrentUser _currentUser;

        public RoomTypeService(IRoomTypeRepository roomTypeRepository, ICurrentUser currentUser)
        {
            _roomTypeRepository = roomTypeRepository;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<RoomType>>> GetAllAsync()
        {
            try
            {
                var list = await _roomTypeRepository.GetAllAsync();
                return ServiceResult<IReadOnlyList<RoomType>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<RoomType>>.Fail("Unable to load room types right now. Please try again.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> GetAllWithCountsAsync()
        {
            try
            {
                var list = await _roomTypeRepository.GetAllWithCountsAsync();
                return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Fail("Unable to load room types right now. Please try again.");
            }
        }

        public async Task<ServiceResult<RoomType>> GetByIdAsync(long id)
        {
            if (id <= 0)
                return ServiceResult<RoomType>.Fail("Room type not found.");

            try
            {
                var roomType = await _roomTypeRepository.GetByIdAsync(id);
                if (roomType is null)
                    return ServiceResult<RoomType>.Fail("Room type not found.");

                return ServiceResult<RoomType>.Ok(roomType);
            }
            catch
            {
                return ServiceResult<RoomType>.Fail("Unable to load the room type right now. Please try again.");
            }
        }

        public async Task<ServiceResult<RoomType>> CreateAsync(SaveRoomTypeRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<RoomType>.Fail("Only administrators can manage room types.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? normalizedDesc = NormalizeDescription(request.Description);
            string? validationError = Validate(trimmedName, request.BaseWeekDayRate, request.BaseWeekEndRate, request.MaxOccupancy, normalizedDesc);
            if (validationError is not null)
                return ServiceResult<RoomType>.Fail(validationError);

            try
            {
                if (await _roomTypeRepository.NameExistsAsync(trimmedName))
                    return ServiceResult<RoomType>.Fail($"A room type named '{trimmedName}' already exists.");

                var roomType = new RoomType
                {
                    Name = trimmedName,
                    BaseWeekDayRate = request.BaseWeekDayRate,
                    BaseWeekEndRate = request.BaseWeekEndRate,
                    MaxOccupancy = request.MaxOccupancy,
                    Description = normalizedDesc
                };

                roomType.RoomTypeId = await _roomTypeRepository.CreateAsync(roomType);
                return ServiceResult<RoomType>.Ok(roomType);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<RoomType>.Fail($"A room type named '{trimmedName}' already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<RoomType>.Fail("One or more room type values are outside the allowed range.");
            }
            catch
            {
                return ServiceResult<RoomType>.Fail("Unable to create the room type right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(long id, SaveRoomTypeRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage room types.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Room type not found.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? normalizedDesc = NormalizeDescription(request.Description);
            string? validationError = Validate(trimmedName, request.BaseWeekDayRate, request.BaseWeekEndRate, request.MaxOccupancy, normalizedDesc);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                var existing = await _roomTypeRepository.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Room type not found.");

                if (await _roomTypeRepository.NameExistsAsync(trimmedName, id))
                    return ServiceResult<bool>.Fail($"A room type named '{trimmedName}' already exists.");

                var roomType = new RoomType
                {
                    RoomTypeId = id,
                    Name = trimmedName,
                    BaseWeekDayRate = request.BaseWeekDayRate,
                    BaseWeekEndRate = request.BaseWeekEndRate,
                    MaxOccupancy = request.MaxOccupancy,
                    Description = normalizedDesc
                };

                bool updated = await _roomTypeRepository.UpdateAsync(roomType);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room type not found.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail($"A room type named '{trimmedName}' already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("One or more room type values are outside the allowed range.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to save changes right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage room types.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Room type not found.");

            try
            {
                var existing = await _roomTypeRepository.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Room type not found.");

                int roomCount = await _roomTypeRepository.CountRoomsAsync(id);
                if (roomCount > 0)
                    return ServiceResult<bool>.Fail($"Can't delete '{existing.Name}' because {roomCount} room(s) use it. Reassign or delete those rooms first.");

                int seasonalRateCount = await _roomTypeRepository.CountSeasonalRatesAsync(id);
                if (seasonalRateCount > 0)
                    return ServiceResult<bool>.Fail($"Can't delete '{existing.Name}' because it has {seasonalRateCount} seasonal rate(s). Delete those first.");

                bool deleted = await _roomTypeRepository.DeleteAsync(id);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room type not found.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("This room type is in use and cannot be deleted.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to delete the room type right now. Please try again.");
            }
        }

        private bool IsAdmin() => _currentUser.User?.Role == UserRoles.Admin;

        private static string? NormalizeDescription(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            var normalized = raw.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            normalized = Regex.Replace(normalized, @"\n{3,}", "\n\n");
            return normalized.Length == 0 ? null : normalized;
        }

        private static string? Validate(string name, decimal weekdayRate, decimal weekendRate, int maxOccupancy, string? description)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Room type name is required.";

            if (name.Length < 2 || name.Length > 60)
                return "Room type name must be between 2 and 60 characters.";

            if (weekdayRate <= 0 || weekdayRate > MaxRate)
                return "Weekday rate must be greater than ₱0 and at most ₱99,999,999.99.";

            if (decimal.Round(weekdayRate, 2) != weekdayRate)
                return "Weekday rate can have at most 2 decimal places.";

            if (weekendRate <= 0 || weekendRate > MaxRate)
                return "Weekend rate must be greater than ₱0 and at most ₱99,999,999.99.";

            if (decimal.Round(weekendRate, 2) != weekendRate)
                return "Weekend rate can have at most 2 decimal places.";

            if (maxOccupancy < 1 || maxOccupancy > 10)
                return "Max occupancy must be between 1 and 10 guests.";

            if (description is not null)
            {
                if (description.Length > 1000)
                    return "Description can be up to 1,000 characters.";

                var nonEmptyLines = description
                    .Split('\n')
                    .Select(l => l.Trim())
                    .Count(l => l.Length > 0);
                if (nonEmptyLines > 12 || RoomDescriptionFormatter.Parse(description).Points.Count > 11)
                    return "Keep the description to a summary and up to 11 short points.";
            }

            return null;
        }
    }
}
