using System.Text.RegularExpressions;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class RoomService : IRoomService
    {
        private const int MaxImagesPerRoom = 10;
        private static readonly Regex RoomNumberRegex = new("^[A-Za-z0-9-]+$", RegexOptions.Compiled);

        private readonly IRoomRepository _roomRepo;
        private readonly IRoomTypeRepository _roomTypeRepo;
        private readonly IRoomImageRepository _imageRepo;
        private readonly IRoomImageStorage _storage;
        private readonly ICurrentUser _currentUser;

        public RoomService(
            IRoomRepository roomRepo,
            IRoomTypeRepository roomTypeRepo,
            IRoomImageRepository imageRepo,
            IRoomImageStorage storage,
            ICurrentUser currentUser)
        {
            _roomRepo = roomRepo;
            _roomTypeRepo = roomTypeRepo;
            _imageRepo = imageRepo;
            _storage = storage;
            _currentUser = currentUser;
        }

        public Task<ServiceResult<IReadOnlyList<RoomListItem>>> ListAsync()
            => GetAllAsync();

        public async Task<ServiceResult<IReadOnlyList<RoomListItem>>> GetAllAsync(long? roomTypeId = null, int? floor = null, string? status = null)
        {
            try
            {
                var list = await _roomRepo.GetAllAsync(roomTypeId, floor, status);
                return ServiceResult<IReadOnlyList<RoomListItem>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<RoomListItem>>.Fail("Unable to load rooms right now. Please try again.");
            }
        }

        public async Task<ServiceResult<Room>> GetByIdAsync(long id)
        {
            if (id <= 0)
                return ServiceResult<Room>.Fail("Room not found.");

            try
            {
                var room = await _roomRepo.GetByIdAsync(id);
                return room is null
                    ? ServiceResult<Room>.Fail("Room not found.")
                    : ServiceResult<Room>.Ok(room);
            }
            catch
            {
                return ServiceResult<Room>.Fail("Unable to load the room right now. Please try again.");
            }
        }

        public async Task<ServiceResult<RoomDetails>> GetDetailsAsync(long id)
        {
            if (id <= 0)
                return ServiceResult<RoomDetails>.Fail("Room not found.");

            try
            {
                var details = await _roomRepo.GetDetailsAsync(id);
                return details is null
                    ? ServiceResult<RoomDetails>.Fail("Room not found.")
                    : ServiceResult<RoomDetails>.Ok(details);
            }
            catch
            {
                return ServiceResult<RoomDetails>.Fail("Unable to load room details right now. Please try again.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<int>>> GetFloorsAsync()
        {
            try
            {
                var floors = await _roomRepo.GetFloorsAsync();
                return ServiceResult<IReadOnlyList<int>>.Ok(floors);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<int>>.Fail("Unable to load floor list right now.");
            }
        }

        public async Task<ServiceResult<long>> CreateAsync(SaveRoomRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<long>.Fail("Only administrators can manage rooms.");

            string trimmedNumber = request.RoomNumber?.Trim() ?? string.Empty;
            string? validationError = ValidateCommon(trimmedNumber, request.RoomTypeId, request.FloorNumber, request.Status);
            if (validationError is not null)
                return ServiceResult<long>.Fail(validationError);

            if (request.Status == RoomStatuses.Occupied)
                return ServiceResult<long>.Fail("Occupied is set automatically by check-in and check-out.");

            try
            {
                if (await _roomTypeRepo.GetByIdAsync(request.RoomTypeId) is null)
                    return ServiceResult<long>.Fail("Please choose a valid room type.");

                if (await _roomRepo.RoomNumberExistsAsync(trimmedNumber))
                    return ServiceResult<long>.Fail($"Room {trimmedNumber} already exists.");

                var room = new Room
                {
                    RoomTypeId = request.RoomTypeId,
                    RoomNumber = trimmedNumber,
                    FloorNumber = (short)request.FloorNumber,
                    Status = request.Status
                };

                long newId = await _roomRepo.CreateAsync(room, []);
                return ServiceResult<long>.Ok(newId);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<long>.Fail($"Room {trimmedNumber} already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<long>.Fail("Please choose a valid room type and status.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to create the room right now. Please try again.");
            }
        }

        public async Task<ServiceResult<Room>> CreateAsync(CreateRoomRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<Room>.Fail("Only administrators can manage rooms.");

            string trimmedNumber = request.RoomNumber?.Trim() ?? string.Empty;
            string? validationError = ValidateCommon(trimmedNumber, request.RoomTypeId, request.FloorNumber, request.Status);
            if (validationError is not null)
                return ServiceResult<Room>.Fail(validationError);

            if (request.Status == RoomStatuses.Occupied)
                return ServiceResult<Room>.Fail("Occupied is set automatically by check-in and check-out.");

            if (request.ImageFilePaths.Count > MaxImagesPerRoom)
                return ServiceResult<Room>.Fail("A room can have up to 10 photos.");

            try
            {
                if (await _roomTypeRepo.GetByIdAsync(request.RoomTypeId) is null)
                    return ServiceResult<Room>.Fail("Please choose a valid room type.");

                if (await _roomRepo.RoomNumberExistsAsync(trimmedNumber))
                    return ServiceResult<Room>.Fail($"Room {trimmedNumber} already exists.");
            }
            catch
            {
                return ServiceResult<Room>.Fail("Unable to validate room details right now. Please try again.");
            }

            var savedPaths = new List<string>();
            try
            {
                foreach (var filePath in request.ImageFilePaths)
                {
                    string relative = await _storage.SaveAsync(filePath);
                    savedPaths.Add(relative);
                }
            }
            catch
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail("One or more selected photos could not be saved.");
            }

            try
            {
                var room = new Room
                {
                    RoomTypeId = request.RoomTypeId,
                    RoomNumber = trimmedNumber,
                    FloorNumber = request.FloorNumber,
                    Status = request.Status
                };

                long newId = await _roomRepo.CreateAsync(room, savedPaths);
                room.RoomId = newId;
                return ServiceResult<Room>.Ok(room);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail($"Room {trimmedNumber} already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail("Please choose a valid room type and status.");
            }
            catch
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail("Unable to create the room right now. Please try again.");
            }
        }

        public Task<ServiceResult<bool>> UpdateAsync(UpdateRoomRequest request)
            => UpdateAsync(request.RoomId, new SaveRoomRequest(request.RoomTypeId, request.RoomNumber, request.FloorNumber, request.Status));

        public async Task<ServiceResult<bool>> UpdateAsync(long id, SaveRoomRequest request)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage rooms.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("Room not found.");

            string trimmedNumber = request.RoomNumber?.Trim() ?? string.Empty;
            string? validationError = ValidateCommon(trimmedNumber, request.RoomTypeId, request.FloorNumber, request.Status);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                var existing = await _roomRepo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Room not found.");

                bool wasOccupied = existing.Status == RoomStatuses.Occupied;
                bool wantsOccupied = request.Status == RoomStatuses.Occupied;
                if (wasOccupied != wantsOccupied)
                    return ServiceResult<bool>.Fail("Occupied is set automatically by check-in and check-out.");

                if (await _roomTypeRepo.GetByIdAsync(request.RoomTypeId) is null)
                    return ServiceResult<bool>.Fail("Please choose a valid room type.");

                if (await _roomRepo.RoomNumberExistsAsync(trimmedNumber, id))
                    return ServiceResult<bool>.Fail($"Room {trimmedNumber} already exists.");

                var room = new Room
                {
                    RoomId = id,
                    RoomTypeId = request.RoomTypeId,
                    RoomNumber = trimmedNumber,
                    FloorNumber = (short)request.FloorNumber,
                    Status = request.Status
                };

                bool updated = await _roomRepo.UpdateAsync(room);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room not found.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail($"Room {trimmedNumber} already exists.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail("Please choose a valid room type and status.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to save room changes right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            var result = await DeleteWithImagesAsync(id);
            if (!result.Success)
                return ServiceResult<bool>.Fail(result.Error ?? "Unable to delete the room.");

            foreach (var path in result.Value ?? [])
                await _storage.DeleteAsync(path);

            return ServiceResult<bool>.Ok(true);
        }

        public async Task<ServiceResult<List<string>>> DeleteWithImagesAsync(long id)
        {
            if (!IsAdmin())
                return ServiceResult<List<string>>.Fail("Only administrators can manage rooms.");

            if (id <= 0)
                return ServiceResult<List<string>>.Fail("Room not found.");

            try
            {
                var existing = await _roomRepo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<List<string>>.Fail("Room not found.");

                int reservationCount = await _roomRepo.CountReservationsAsync(id);
                if (reservationCount > 0)
                    return ServiceResult<List<string>>.Fail($"Can't delete Room {existing.RoomNumber} because it has {reservationCount} reservation(s). Set it to Maintenance instead.");

                var images = await _imageRepo.GetByRoomIdAsync(id);
                var paths = images.Select(i => i.ImagePath).ToList();

                bool deleted = await _roomRepo.DeleteAsync(id);
                return deleted
                    ? ServiceResult<List<string>>.Ok(paths)
                    : ServiceResult<List<string>>.Fail("Room not found.");
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<List<string>>.Fail("This room has existing reservations and cannot be deleted. Set it to Maintenance instead.");
            }
            catch
            {
                return ServiceResult<List<string>>.Fail("Unable to delete the room right now. Please try again.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<RoomImage>>> GetImagesAsync(long roomId)
        {
            try
            {
                var images = await _imageRepo.GetByRoomIdAsync(roomId);
                return ServiceResult<IReadOnlyList<RoomImage>>.Ok(images);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<RoomImage>>.Fail("Unable to load room photos right now.");
            }
        }

        public async Task<ServiceResult<RoomImage>> AddImageAsync(long roomId, string sourceFilePath)
        {
            if (!IsAdmin())
                return ServiceResult<RoomImage>.Fail("Only administrators can manage rooms.");

            try
            {
                var currentImages = await _imageRepo.GetByRoomIdAsync(roomId);
                if (currentImages.Count >= MaxImagesPerRoom)
                    return ServiceResult<RoomImage>.Fail("A room can have up to 10 photos.");

                string relativePath = await _storage.SaveAsync(sourceFilePath);
                try
                {
                    bool isPrimary = currentImages.Count == 0;
                    long imageId = await _imageRepo.AddAsync(roomId, relativePath, isPrimary);
                    return ServiceResult<RoomImage>.Ok(new RoomImage
                    {
                        RoomImageId = imageId,
                        RoomId = roomId,
                        ImagePath = relativePath,
                        IsPrimary = isPrimary
                    });
                }
                catch
                {
                    await _storage.DeleteAsync(relativePath);
                    throw;
                }
            }
            catch
            {
                return ServiceResult<RoomImage>.Fail("Unable to upload the photo right now. Please try again.");
            }
        }

        public async Task<ServiceResult<List<RoomImage>>> AddImagesAsync(long roomId, IEnumerable<string> imagePaths)
        {
            if (!IsAdmin())
                return ServiceResult<List<RoomImage>>.Fail("Only administrators can manage rooms.");

            var paths = imagePaths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .ToList();

            if (paths.Count == 0)
                return ServiceResult<List<RoomImage>>.Ok([]);

            try
            {
                var room = await _roomRepo.GetByIdAsync(roomId);
                if (room is null)
                    return ServiceResult<List<RoomImage>>.Fail("Room not found.");

                int currentCount = await _imageRepo.CountByRoomAsync(roomId);
                if (currentCount + paths.Count > MaxImagesPerRoom)
                    return ServiceResult<List<RoomImage>>.Fail("A room can have up to 10 photos.");

                var added = new List<RoomImage>(paths.Count);
                for (int i = 0; i < paths.Count; i++)
                {
                    bool isPrimary = currentCount == 0 && i == 0;
                    long imageId = await _imageRepo.AddAsync(roomId, paths[i], isPrimary);
                    added.Add(new RoomImage
                    {
                        RoomImageId = imageId,
                        RoomId = roomId,
                        ImagePath = paths[i],
                        IsPrimary = isPrimary
                    });
                }

                return ServiceResult<List<RoomImage>>.Ok(added);
            }
            catch
            {
                return ServiceResult<List<RoomImage>>.Fail("Unable to save the uploaded photos right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> DeleteImageAsync(long roomId, long imageId)
        {
            var result = await DeleteImageWithPathAsync(roomId, imageId);
            if (!result.Success)
                return ServiceResult<bool>.Fail(result.Error ?? "Unable to remove the photo.");

            if (!string.IsNullOrWhiteSpace(result.Value))
                await _storage.DeleteAsync(result.Value);

            return ServiceResult<bool>.Ok(true);
        }

        public async Task<ServiceResult<string>> DeleteImageWithPathAsync(long roomId, long imageId)
        {
            if (!IsAdmin())
                return ServiceResult<string>.Fail("Only administrators can manage rooms.");

            try
            {
                var images = await _imageRepo.GetByRoomIdAsync(roomId);
                var target = images.FirstOrDefault(x => x.RoomImageId == imageId);
                if (target is null)
                    return ServiceResult<string>.Fail("Photo not found.");

                string deletedPath = await _imageRepo.DeleteAsync(imageId);
                if (target.IsPrimary)
                    await _imageRepo.PromoteOldestAsync(roomId);

                return ServiceResult<string>.Ok(deletedPath);
            }
            catch
            {
                return ServiceResult<string>.Fail("Unable to remove the photo right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> SetPrimaryImageAsync(long roomId, long imageId)
        {
            if (!IsAdmin())
                return ServiceResult<bool>.Fail("Only administrators can manage rooms.");

            try
            {
                var images = await _imageRepo.GetByRoomIdAsync(roomId);
                if (!images.Any(x => x.RoomImageId == imageId))
                    return ServiceResult<bool>.Fail("Photo not found.");

                await _imageRepo.SetPrimaryAsync(roomId, imageId);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to update the primary photo right now. Please try again.");
            }
        }

        private bool IsAdmin() => _currentUser.User?.Role == UserRoles.Admin;

        private static string? ValidateCommon(string roomNumber, long roomTypeId, int floorNumber, string status)
        {
            if (roomTypeId <= 0)
                return "Please choose a valid room type.";

            if (string.IsNullOrWhiteSpace(roomNumber))
                return "Room number is required.";

            if (roomNumber.Length > 12 || !RoomNumberRegex.IsMatch(roomNumber))
                return "Room number must be 1–12 characters (letters, digits, or hyphens only).";

            if (floorNumber < 1 || floorNumber > 99)
                return "Floor number must be between 1 and 99.";

            if (!RoomStatuses.All.Contains(status))
                return "Please choose a valid room status.";

            return null;
        }
    }
}
