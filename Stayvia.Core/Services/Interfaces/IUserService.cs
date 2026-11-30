using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IUserService
    {
        Task<ServiceResult<IReadOnlyList<UserListItem>>> GetAllAsync();
        Task<ServiceResult<UserListItem>> GetByIdAsync(long id);
        Task<ServiceResult<long>> CreateStaffAsync(SaveUserRequest request);
        Task<ServiceResult<bool>> UpdateAsync(long id, SaveUserRequest request);
        Task<ServiceResult<bool>> AdminRemoveGoogleLinkAsync(long targetUserId);
    }
}

