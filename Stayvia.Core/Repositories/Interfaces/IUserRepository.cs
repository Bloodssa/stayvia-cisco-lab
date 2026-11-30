using db1.Entities;
using db1.Entities.Dto;

namespace db1.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<User?> GetByIdAsync(long userId);
        Task<User?> GetByUsernameOrEmailAsync(string identifier);
        Task<User?> GetByGoogleIdAsync(string googleId);
        Task<User?> GetByEmailAsync(string email);
        Task<bool> UsernameExistsAsync(string username);
        Task<bool> EmailExistsAsync(string email);
        Task<bool> UsernameExistsAsync(string username, long? excludeId);
        Task<bool> EmailExistsAsync(string email, long? excludeId);
        Task<long> CreateAsync(User user);
        Task LinkGoogleAsync(long userId, string googleId);

        Task<IReadOnlyList<UserListItem>> GetAllAsync(bool excludeAdmin);
        Task<bool> UpdateAsync(User user);
        Task<bool> UpdateProfileAsync(long userId, string firstName, string lastName, string email, string contactNumber, Address address);
        Task<bool> UpdatePasswordAsync(long userId, string hashedPassword);
        Task<bool> SetPasswordAsync(long userId, string hashedPassword);
        Task SetGoogleIdAsync(long userId, string googleId);
        Task ClearGoogleIdAsync(long userId);
        Task<bool> CompleteProfileAsync(long userId, string firstName, string lastName, string contactNumber, Address address);
        Task<bool> RemoveGoogleLinkAsync(long userId);
    }
}