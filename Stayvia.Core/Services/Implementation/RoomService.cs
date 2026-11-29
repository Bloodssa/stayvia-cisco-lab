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
        private static readonly string[] ValidStatuses = { "Vacant", "Occupied", "Maintenance" };

        private readonly IRoomRepository _roomRepo;
        private readonly IRoomImageRepository _imageRepo;
        private readonly IRoomImageStorage _storage;
        private readonly ICurrentUser _currentUser;

        public RoomService(
            IRoomRepository roomRepo,
            IRoomImageRepository imageRepo,
            IRoomImageStorage storage,
            ICurrentUser currentUser
        )
        {
            _roomRepo  = roomRepo;
            _imageRepo = imageRepo;
            _storage   = storage;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<RoomListItem>>> ListAsync()
        {
            try
            {
                var list = await _roomRepo.GetAllAsync();
                return ServiceResult<IReadOnlyList<RoomListItem>>.Ok(list);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<RoomListItem>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<RoomListItem>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<Room>> GetByIdAsync(long id)
        {
            try
            {
                var room = await _roomRepo.GetByIdAsync(id);
                return room is null
                    ? ServiceResult<Room>.Fail("Room not found.")
                    : ServiceResult<Room>.Ok(room);
            }
            catch (SqlException ex)
            {
                return ServiceResult<Room>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<Room>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<Room>> CreateAsync(CreateRoomRequest request)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<Room>.Fail("Only administrators can create rooms.");

            string? validationError = Validate(request.RoomNumber, request.RoomTypeId, request.FloorNumber, request.Status);
            if (validationError is not null)
                return ServiceResult<Room>.Fail(validationError);

            if (request.ImageFilePaths.Count > 10)
                return ServiceResult<Room>.Fail("A room may not have more than 10 photos.");

            // Check duplicate room number
            try
            {
                if (await _roomRepo.RoomNumberExistsAsync(request.RoomNumber))
                    return ServiceResult<Room>.Fail($"Room number '{request.RoomNumber}' is already in use.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<Room>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }

            // Save images to disk first
            var savedPaths = new List<string>();
            try
            {
                foreach (var filePath in request.ImageFilePaths)
                {
                    string relative = await _storage.SaveAsync(filePath);
                    savedPaths.Add(relative);
                }
            }
            catch (Exception ex)
            {
                // Roll back any files already saved
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail($"Failed to save image: {ex.Message}");
            }

            // Write to database
            try
            {
                var room = new Room
                {
                    RoomTypeId  = request.RoomTypeId,
                    RoomNumber  = request.RoomNumber.Trim(),
                    FloorNumber = request.FloorNumber,
                    Status      = request.Status
                };

                long newId = await _roomRepo.CreateAsync(room, savedPaths);
                room.RoomId = newId;
                return ServiceResult<Room>.Ok(room);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail($"Room number '{request.RoomNumber}' is already in use.");
            }
            catch (SqlException ex)
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                foreach (var p in savedPaths) await _storage.DeleteAsync(p);
                return ServiceResult<Room>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(UpdateRoomRequest request)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can update rooms.");

            string? validationError = Validate(request.RoomNumber, request.RoomTypeId, request.FloorNumber, request.Status);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                if (await _roomRepo.RoomNumberExistsAsync(request.RoomNumber, request.RoomId))
                    return ServiceResult<bool>.Fail($"Room number '{request.RoomNumber}' is already in use by another room.");

                var room = new Room
                {
                    RoomId      = request.RoomId,
                    RoomTypeId  = request.RoomTypeId,
                    RoomNumber  = request.RoomNumber.Trim(),
                    FloorNumber = request.FloorNumber,
                    Status      = request.Status
                };

                bool updated = await _roomRepo.UpdateAsync(room);
                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("Room not found or no changes were made.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail($"Room number '{request.RoomNumber}' is already in use.");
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

        public async Task<ServiceResult<bool>> DeleteAsync(long id)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can delete rooms.");

            try
            {
                // Collect image paths before deleting from DB
                var images = await _imageRepo.GetByRoomIdAsync(id);

                bool deleted = await _roomRepo.DeleteAsync(id);
                if (!deleted)
                    return ServiceResult<bool>.Fail("Room not found.");

                // Delete files after successful DB delete (silently)
                foreach (var img in images)
                    await _storage.DeleteAsync(img.ImagePath);

                return ServiceResult<bool>.Ok(true);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return ServiceResult<bool>.Fail(
                    "This room has existing reservations and cannot be deleted. Set it to Maintenance instead.");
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

        public async Task<ServiceResult<IReadOnlyList<RoomImage>>> GetImagesAsync(long roomId)
        {
            try
            {
                var images = await _imageRepo.GetByRoomIdAsync(roomId);
                return ServiceResult<IReadOnlyList<RoomImage>>.Ok(images);
            }
            catch (SqlException ex)
            {
                return ServiceResult<IReadOnlyList<RoomImage>>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<IReadOnlyList<RoomImage>>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<RoomImage>> AddImageAsync(long roomId, string sourceFilePath)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<RoomImage>.Fail("Only administrators can manage room photos.");

            try
            {
                var currentImages = await _imageRepo.GetByRoomIdAsync(roomId);
                if (currentImages.Count >= 10)
                    return ServiceResult<RoomImage>.Fail("A room may not have more than 10 photos.");

                string relativePath = await _storage.SaveAsync(sourceFilePath);
                try
                {
                    bool isPrimary = currentImages.Count == 0;
                    long imageId = await _imageRepo.AddAsync(roomId, relativePath, isPrimary);
                    var newImage = new RoomImage
                    {
                        RoomImageId = imageId,
                        RoomId = roomId,
                        ImagePath = relativePath,
                        IsPrimary = isPrimary
                    };
                    return ServiceResult<RoomImage>.Ok(newImage);
                }
                catch
                {
                    await _storage.DeleteAsync(relativePath);
                    throw;
                }
            }
            catch (SqlException ex)
            {
                return ServiceResult<RoomImage>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return ServiceResult<RoomImage>.Fail(ex.Message);
            }
        }

        public async Task<ServiceResult<bool>> DeleteImageAsync(long roomId, long imageId)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can manage room photos.");

            try
            {
                var images = await _imageRepo.GetByRoomIdAsync(roomId);
                var target = images.FirstOrDefault(x => x.RoomImageId == imageId);
                if (target == null)
                    return ServiceResult<bool>.Fail("Image not found.");

                string deletedPath = await _imageRepo.DeleteAsync(imageId);
                if (target.IsPrimary)
                {
                    await _imageRepo.PromoteOldestAsync(roomId);
                }

                await _storage.DeleteAsync(deletedPath);
                return ServiceResult<bool>.Ok(true);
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

        public async Task<ServiceResult<bool>> SetPrimaryImageAsync(long roomId, long imageId)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can manage room photos.");

            try
            {
                await _imageRepo.SetPrimaryAsync(roomId, imageId);
                return ServiceResult<bool>.Ok(true);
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

        private static string? Validate(string roomNumber, long roomTypeId, short floorNumber, string status)
        {
            roomNumber = roomNumber?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(roomNumber))
                return "Room Number is required.";
            if (roomNumber.Length > 12)
                return "Room Number must be 12 characters or fewer.";
            if (roomTypeId <= 0)
                return "Please select a valid Room Type.";
            if (floorNumber < 1)
                return "Floor number must be at least 1.";
            if (!ValidStatuses.Contains(status))
                return $"Status must be one of: {string.Join(", ", ValidStatuses)}.";

            return null;
        }
    }
}
