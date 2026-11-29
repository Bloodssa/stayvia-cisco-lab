using db1.Entities;
using db1.Entities.Dto;

namespace db1.Services.Interfaces
{
    public interface IRoomTypeService
    {
        Task<ServiceResult<IReadOnlyList<RoomType>>> GetAllAsync();
        Task<ServiceResult<RoomType>> GetByIdAsync(long id);
        Task<ServiceResult<RoomType>> CreateAsync(CreateRoomTypeRequest request);
        Task<ServiceResult<bool>> UpdateAsync(UpdateRoomTypeRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);
    }
}

