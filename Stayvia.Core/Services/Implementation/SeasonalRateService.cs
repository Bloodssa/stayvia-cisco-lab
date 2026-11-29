using System.Globalization;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class SeasonalRateService : ISeasonalRateService
    {
        private readonly ISeasonalRateRepository _seasonalRepo;
        private readonly IRoomTypeRepository _roomTypeRepo;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _timeProvider;

        public SeasonalRateService(
            ISeasonalRateRepository seasonalRepo,
            IRoomTypeRepository roomTypeRepo,
            ICurrentUser currentUser,
            TimeProvider timeProvider)
        {
            _seasonalRepo = seasonalRepo;
            _roomTypeRepo = roomTypeRepo;
            _currentUser = currentUser;
            _timeProvider = timeProvider;
        }

        public async Task<ServiceResult<IReadOnlyList<SeasonalRateListItem>>> GetAllAsync(long? roomTypeId = null)
        {
            try
            {
                var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
                var list = await _seasonalRepo.GetAllAsync(roomTypeId, today);
                return ServiceResult<IReadOnlyList<SeasonalRateListItem>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<SeasonalRateListItem>>.Fail("Unable to load seasonal rates right now. Please try again.");
            }
        }

        public async Task<ServiceResult<SeasonalRate>> GetByIdAsync(long id)
        {
            if (id <= 0)
                return ServiceResult<SeasonalRate>.Fail("Seasonal rate not found.");

            try
            {
                var item = await _seasonalRepo.GetByIdAsync(id);
                return item is null
                    ? ServiceResult<SeasonalRate>.Fail("Seasonal rate not found.")
                    : ServiceResult<SeasonalRate>.Ok(item);
            }
            catch
            {
                return ServiceResult<SeasonalRate>.Fail("Unable to load the seasonal rate right now. Please try again.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<long>>> CreateAsync(SaveSeasonalRateRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<IReadOnlyList<long>>.Fail("Only administrators can manage seasonal rates.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = ValidateCommon(trimmedName, request.StartDate, request.EndDate, request.RateMultiplier);
            if (validationError is not null)
                return ServiceResult<IReadOnlyList<long>>.Fail(validationError);

            var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
            if (request.EndDate < today)
                return ServiceResult<IReadOnlyList<long>>.Fail("This season has already ended.");

            var distinctRoomTypeIds = request.RoomTypeIds?.Where(x => x > 0).Distinct().ToList() ?? [];
            if (distinctRoomTypeIds.Count == 0)
                return ServiceResult<IReadOnlyList<long>>.Fail("Please choose at least one room type.");

            try
            {
                var allRoomTypes = (await _roomTypeRepo.GetAllAsync()).ToDictionary(rt => rt.RoomTypeId);
                foreach (var rtId in distinctRoomTypeIds)
                {
                    if (!allRoomTypes.ContainsKey(rtId))
                        return ServiceResult<IReadOnlyList<long>>.Fail("Please choose at least one room type.");
                }

                foreach (var rtId in distinctRoomTypeIds)
                {
                    var overlaps = await _seasonalRepo.FindOverlapsAsync(rtId, request.StartDate, request.EndDate);
                    if (overlaps.Count > 0)
                    {
                        var first = overlaps[0];
                        var rtName = allRoomTypes[rtId].Name;
                        return ServiceResult<IReadOnlyList<long>>.Fail(FormatOverlapError(first, rtName));
                    }
                }

                var toCreate = distinctRoomTypeIds.Select(rtId => new SeasonalRate
                {
                    RoomTypeId = rtId,
                    Name = trimmedName,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                    RateMultiplier = request.RateMultiplier
                }).ToList();

                var ids = await _seasonalRepo.CreateManyAsync(toCreate);
                return ServiceResult<IReadOnlyList<long>>.Ok(ids);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<IReadOnlyList<long>>.Fail("One or more seasonal rate values are invalid.");
            }
            catch
            {
                return ServiceResult<IReadOnlyList<long>>.Fail("Unable to create seasonal rates right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(long id, SaveSeasonalRateRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage seasonal rates.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Seasonal rate not found.");

            string trimmedName = request.Name?.Trim() ?? string.Empty;
            string? validationError = ValidateCommon(trimmedName, request.StartDate, request.EndDate, request.RateMultiplier);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            var distinctRoomTypeIds = request.RoomTypeIds?.Where(x => x > 0).Distinct().ToList() ?? [];
            if (distinctRoomTypeIds.Count != 1)
                return ServiceResult<bool>.Fail("Please choose a valid room type.");

            long rtId = distinctRoomTypeIds[0];

            try
            {
                var existing = await _seasonalRepo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Seasonal rate not found.");

                var roomType = await _roomTypeRepo.GetByIdAsync(rtId);
                if (roomType is null)
                    return ServiceResult<bool>.Fail("Please choose a valid room type.");

                var overlaps = await _seasonalRepo.FindOverlapsAsync(rtId, request.StartDate, request.EndDate, id);
                if (overlaps.Count > 0)
                    return ServiceResult<bool>.Fail(FormatOverlapError(overlaps[0], roomType.Name));

                var updated = await _seasonalRepo.UpdateAsync(new SeasonalRate
                {
                    SeasonalRateId = id,
                    RoomTypeId = rtId,
                    Name = trimmedName,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                    RateMultiplier = request.RateMultiplier
                });

                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Seasonal rate not found.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("One or more seasonal rate values are invalid.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to save changes right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage seasonal rates.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Seasonal rate not found.");

            try
            {
                bool deleted = await _seasonalRepo.DeleteAsync(id);
                return deleted
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Seasonal rate not found.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("This seasonal rate cannot be deleted right now.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to delete the seasonal rate right now. Please try again.");
            }
        }

        private bool IsAdmin() => _currentUser.User?.Role == UserRoles.Admin;

        private static string FormatOverlapError(SeasonalRate overlap, string roomTypeName)
        {
            string startStr = overlap.StartDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            string endStr = overlap.EndDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            return $"Overlaps with '{overlap.Name}' ({startStr} – {endStr}) for {roomTypeName}.";
        }

        private static string? ValidateCommon(string name, DateOnly startDate, DateOnly endDate, decimal multiplier)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Season name is required.";

            if (name.Length < 2 || name.Length > 80)
                return "Season name must be between 2 and 80 characters.";

            if (endDate < startDate)
                return "End date must be on or after the start date.";

            if (multiplier < 0.10m || multiplier > 5.00m)
                return "Rate change must be between −90% and +400%.";

            if (decimal.Round(multiplier, 2) != multiplier)
                return "Rate change can have at most 2 decimal places.";

            if (multiplier == 1.00m)
                return "A season must change the rate (use a value other than 0%).";

            return null;
        }
    }
}

