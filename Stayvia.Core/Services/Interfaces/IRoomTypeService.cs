using db1.Entities;
using db1.Entities.Dto;

namespace db1.Services.Interfaces
{
    public interface IRoomTypeService
    {
        Task<ServiceResult<IReadOnlyList<RoomType>>> GetAllAsync();
        Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> GetAllWithCountsAsync();
        Task<ServiceResult<RoomType>> GetByIdAsync(long id);
        Task<ServiceResult<RoomType>> CreateAsync(SaveRoomTypeRequest request);
        Task<ServiceResult<bool>> UpdateAsync(long id, SaveRoomTypeRequest request);
        Task<ServiceResult<bool>> DeleteAsync(long id);
    }
}
