using db1.Entities;
using db1.Entities.Dto;
using db1.Services;

namespace db1.Services.Interfaces
{
    public interface IAccountService
    {
        Task<ServiceResult<GuestProfileDto>> GetProfileAsync();
        Task<ServiceResult<User>> UpdateProfileAsync(UpdateProfileRequest request);
        Task<ServiceResult<bool>> ChangePasswordAsync(ChangePasswordRequest request);
    }
}

