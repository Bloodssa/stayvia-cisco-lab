using db1.Entities;
using db1.Entities.Dto;

namespace db1.Services.Interfaces
{
    public interface IAuthService
    {
        Task<ServiceResult<User>> LoginAsync(LoginRequest request);
        Task<ServiceResult<User>> RegisterGuestAsync(RegisterRequest request);
        Task<ServiceResult<User>> LoginWithGoogleAsync(GoogleLoginRequest request);
    }
}