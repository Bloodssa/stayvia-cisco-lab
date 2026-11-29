using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IRoomService
    {
        Task<ServiceResult<IReadOnlyList<RoomListItem>>> ListAsync();
        Task<ServiceResult<Room>> GetByIdAsync(long id);
        Task<ServiceResult<Room>> CreateAsync(CreateRoomRequest request);
        Task<ServiceResult<bool>> UpdateAsync(UpdateRoomRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);

        Task<ServiceResult<IReadOnlyList<RoomImage>>> GetImagesAsync(long roomId);
        Task<ServiceResult<RoomImage>> AddImageAsync(long roomId, string sourceFilePath);
        Task<ServiceResult<bool>> DeleteImageAsync(long roomId, long imageId);
        Task<ServiceResult<bool>> SetPrimaryImageAsync(long roomId, long imageId);
    }
}
