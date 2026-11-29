using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IRoomService
    {
        Task<ServiceResult<IReadOnlyList<RoomListItem>>> ListAsync();
        Task<ServiceResult<IReadOnlyList<RoomListItem>>> GetAllAsync(long? roomTypeId = null, int? floor = null, string? status = null);
        Task<ServiceResult<Room>> GetByIdAsync(long id);
        Task<ServiceResult<RoomDetails>> GetDetailsAsync(long id);
        Task<ServiceResult<IReadOnlyList<int>>> GetFloorsAsync();

        Task<ServiceResult<Room>> CreateAsync(CreateRoomRequest request);
        Task<ServiceResult<long>> CreateAsync(SaveRoomRequest request);
        Task<ServiceResult<bool>> UpdateAsync(UpdateRoomRequest request);
        Task<ServiceResult<bool>> UpdateAsync(long id, SaveRoomRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);
        Task<ServiceResult<List<string>>> DeleteWithImagesAsync(long id);

        Task<ServiceResult<IReadOnlyList<RoomImage>>> GetImagesAsync(long roomId);
        Task<ServiceResult<RoomImage>> AddImageAsync(long roomId, string sourceFilePath);
        Task<ServiceResult<List<RoomImage>>> AddImagesAsync(long roomId, IEnumerable<string> imagePaths);
        Task<ServiceResult<bool>> DeleteImageAsync(long roomId, long imageId);
        Task<ServiceResult<string>> DeleteImageWithPathAsync(long roomId, long imageId);
        Task<ServiceResult<bool>> SetPrimaryImageAsync(long roomId, long imageId);
    }
}
